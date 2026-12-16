using System.Text.Json;
using MySqlConnector;

namespace AnimalFighter;

internal sealed record MatchRecord(string MatchId, string MapId, string Outcome,
    DateTime FinishedUtc, IReadOnlyList<ResultView> Results, DateTime? StartedUtc = null,
    string? EndReason = null, Dictionary<int, string>? PlayerIds = null, List<MatchEvent>? Events = null)
{
    internal static MatchRecord From(Match game) => new(game.MatchId, game.MapId, game.Outcome,
        game.FinishedUtc, game.Results, game.StartedUtc, game.EndReason, game.PlayerIds, game.Events);

    // 계정 기능 이전에 저장한 JSON에는 접속 번호와 닉네임만 있다.
    public string KeyFor(int id) => PlayerIds?.GetValueOrDefault(id)
        ?? PlayerAccount.GuestKey(Results.Single(p => p.Id == id).Name);
}

internal sealed class ResultStore : IDisposable
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true, WriteIndented = true };
    private readonly string directory;
    private readonly PlayerDatabase? mysql;
    private readonly Leaderboard? redis;
    private readonly MatchArchive? mongo;
    private readonly SemaphoreSlim pending = new(1, 1);

    public ResultStore(string dataDirectory, Dictionary<string, string>? local = null)
    {
        directory = Path.GetFullPath(Path.Combine(dataDirectory, "matches"));
        Directory.CreateDirectory(directory);
        var file = Path.Combine(AppContext.BaseDirectory, "dbsettings.json");
        var config = local == null && File.Exists(file)
            ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file)) : null;
        string? Setting(string name)
        {
            if (local != null) return local[name];
            string? value = Environment.GetEnvironmentVariable("ANIMALFIGHTER_" + name.ToUpperInvariant());
            if (string.IsNullOrWhiteSpace(value)) value = config?.GetValueOrDefault(name);
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }
        if (Setting("MySql") is string sql) mysql = new PlayerDatabase(sql);
        if (Setting("Redis") is string cache) redis = new Leaderboard(cache);
        if (Setting("Mongo") is string logs) mongo = new MatchArchive(logs);
        Console.WriteLine($"경기 기록: {directory}");
        Console.WriteLine($"연동 설정 | MySQL {Status(mysql)} | Redis {Status(redis)} | MongoDB {Status(mongo)}");
        static string Status(object? db) => db == null ? "미설정" : "사용";
    }

    public async Task<(PlayerAccount? Account, string Error)> AuthenticateAsync(Wire packet)
    {
        var user = (packet.LoginId ?? "").Trim();
        string password = packet.Password ?? "";
        string name = (packet.Name ?? "").Trim();
        if (mysql == null) return (null, "계정을 사용하려면 서버에 MySQL을 설정하세요.");
        if (user.Length is < 3 or > 24 || user.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_'))
            return (null, "아이디는 영문, 숫자, 밑줄로 3~24자입니다.");
        if (password.Length is < 8 or > 64) return (null, "비밀번호는 8~64자로 입력하세요.");
        if (packet.Register && (name.Length is < 1 or > 20 || name.Any(char.IsControl)))
            return (null, "닉네임은 1~20자로 입력해 주세요.");
        try
        {
            var account = await mysql.SignInAsync(user, password, name, packet.Register);
            return (account, account == null ? "아이디 또는 비밀번호를 확인하세요." : "");
        }
        catch (MySqlException e) when (e.Number == 1062) { return (null, "이미 사용 중인 아이디 또는 닉네임입니다."); }
        catch (Exception e)
        {
            Report("MySQL", e);
            return (null, "계정 접속 실패. MySQL 연결과 테이블을 확인하세요.");
        }
    }

    public async Task<object> ProfileAsync(string key, string name)
    {
        var rankTask = redis == null ? null : ReadAsync("Redis", redis.ReadAsync(key, name));
        var logTask = mongo == null ? null : ReadAsync("MongoDB", mongo.RecentAsync(key));
        var board = rankTask == null ? null : await rankTask;
        var history = logTask == null ? null : await logTask;
        return new
        {
            Type = "profile", RankOnline = board != null, HistoryOnline = history != null,
            Top = board?.Top ?? [], Mine = board?.Mine, Recent = history ?? []
        };
    }

    public async Task<object> TimelineAsync(string key, string matchId)
    {
        string[]? lines = null;
        if (mongo != null && matchId is { Length: > 0 and <= 64 })
        {
            try { lines = await mongo.TimelineAsync(key, matchId); }
            catch (Exception e) { Report("MongoDB", e); }
        }
        string message = lines switch
        {
            null => "경기 기록을 불러올 수 없습니다.",
            { Length: 0 } => "상세 기록이 없는 경기입니다.",
            _ => ""
        };
        return new { Type = "timeline", MatchId = matchId, EventLines = lines ?? [], Message = message };
    }

    private static async Task<T?> ReadAsync<T>(string db, Task<T> query) where T : class
    {
        try { return await query; }
        catch (Exception e) { Report(db, e); return null; }
    }

    public async Task SaveAsync(Match game)
    {
        var record = MatchRecord.From(game);
        if (record.MatchId.Length == 0 || record.MatchId.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-'))
            throw new ArgumentException("잘못된 경기 ID");
        var path = Path.Combine(directory, record.MatchId + ".json");
        if (!File.Exists(path))
        {
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(record, Json));
                try { File.Move(temp, path); }
                catch (IOException) when (File.Exists(path)) { }
            }
            finally { File.Delete(temp); }
        }
        if (pending.CurrentCount == 0) pending.Release();
    }

    // 한 저장소가 응답하지 않아도 다음 경기의 JSON 저장과 나머지 두 저장소는 계속 처리한다.
    public async Task SynchronizeAsync(CancellationToken stop)
    {
        if (mysql == null && redis == null && mongo == null) return;
        while (!stop.IsCancellationRequested)
        {
            try { await pending.WaitAsync(TimeSpan.FromSeconds(15), stop); }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
            await FlushAsync();
        }
        await FlushAsync();
    }

    private async Task FlushAsync()
    {
        var jobs = new List<Task>();
        if (mysql != null) jobs.Add(UploadAsync("MySQL", ".synced", mysql.SaveAsync));
        if (mongo != null) jobs.Add(UploadAsync("MongoDB", ".mongo", mongo.SaveAsync));
        if (redis != null) jobs.Add(UploadAsync("Redis", null, redis.SaveAsync));
        await Task.WhenAll(jobs);
    }

    private async Task UploadAsync(string db, string? extension, Func<MatchRecord, Task> save)
    {
        try
        {
            if (extension == null) await redis!.CheckCacheAsync();
            foreach (var file in Directory.EnumerateFiles(directory, "*.json"))
            {
                var marker = Path.ChangeExtension(file, extension);
                if (extension == null ? redis!.Contains(Path.GetFileNameWithoutExtension(file)) : File.Exists(marker)) continue;
                MatchRecord? record;
                try { record = JsonSerializer.Deserialize<MatchRecord>(await File.ReadAllTextAsync(file), Json); }
                catch (JsonException) { record = null; }
                if (record?.Results is not { Count: >= 2 and <= 4 } || record.MatchId != Path.GetFileNameWithoutExtension(file))
                {
                    Console.Error.WriteLine($"경기 기록 형식 확인: {Path.GetFileName(file)}");
                    continue;
                }
                await save(record);
                if (extension != null) await File.WriteAllTextAsync(marker, "");
            }
        }
        catch (Exception e) { Report(db, e); }
    }

    private static void Report(string db, Exception error)
    {
        string detail = error is MySqlException sql ? $"MySQL {sql.Number}" : error.GetType().Name;
        Console.Error.WriteLine($"[{db}] 연결 또는 처리 대기 ({detail})");
    }

    public void Dispose()
    {
        redis?.Dispose();
        mongo?.Dispose();
        pending.Dispose();
    }
}
