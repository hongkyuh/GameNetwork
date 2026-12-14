using System.Text.Json;
using MySqlConnector;

namespace AnimalFighter;

internal sealed record MatchRecord(string MatchId, string MapId, string Outcome,
    DateTime FinishedUtc, IReadOnlyList<ResultView> Results);

internal sealed class ResultStore
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true, WriteIndented = true };
    private readonly string directory;
    private readonly string? mysql;
    private readonly SemaphoreSlim upload = new(1);

    public ResultStore(string dataDirectory)
    {
        directory = Path.GetFullPath(Path.Combine(dataDirectory, "matches"));
        Directory.CreateDirectory(directory);
        var settings = Path.Combine(AppContext.BaseDirectory, "dbsettings.json");
        mysql = Environment.GetEnvironmentVariable("ANIMALFIGHTER_MYSQL");
        if (string.IsNullOrWhiteSpace(mysql) && File.Exists(settings))
        {
            using var config = JsonDocument.Parse(File.ReadAllText(settings));
            mysql = config.RootElement.GetProperty("MySql").GetString();
        }
        Console.WriteLine($"경기 기록: {directory}");
        if (!string.IsNullOrWhiteSpace(mysql))
            _ = RetryUploadsAsync();
    }

    public async Task SaveAsync(string matchId, string mapId, string outcome, IReadOnlyList<ResultView> results)
    {
        // 경기 ID는 서버가 생성한다. 같은 판을 다시 받아도 최초 결과를 보존한다.
        if (matchId.Length == 0 || matchId.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-'))
            throw new ArgumentException("잘못된 경기 ID", nameof(matchId));
        var path = Path.Combine(directory, matchId + ".json");
        if (!File.Exists(path))
        {
            var record = new MatchRecord(matchId, mapId, outcome, DateTime.UtcNow, results);
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(record, Json));
                try { File.Move(temp, path); }
                catch (IOException) when (File.Exists(path)) { }
            }
            finally { File.Delete(temp); }
        }
        await FlushAsync();
    }

    private async Task RetryUploadsAsync()
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        do { await FlushAsync(); } while (await timer.WaitForNextTickAsync());
    }

    public async Task FlushAsync()
    {
        if (string.IsNullOrWhiteSpace(mysql)) return;
        await upload.WaitAsync();
        try
        {
            foreach (var file in Directory.EnumerateFiles(directory, "*.json"))
            {
                var marker = Path.ChangeExtension(file, ".synced");
                if (File.Exists(marker)) continue;
                var match = JsonSerializer.Deserialize<MatchRecord>(await File.ReadAllTextAsync(file), Json)
                    ?? throw new InvalidDataException("경기 기록을 읽을 수 없습니다.");
                await WriteMySqlAsync(match);
                await File.WriteAllTextAsync(marker, "");
            }
        }
        catch (Exception e) when (e is IOException or MySqlException or JsonException or InvalidDataException)
        {
            Console.Error.WriteLine($"MySQL 저장 대기: {e.Message}");
        }
        finally { upload.Release(); }
    }

    private async Task WriteMySqlAsync(MatchRecord match)
    {
        // 9주차 MatchRepository처럼 경기와 참가자 전적을 한 트랜잭션으로 저장한다.
        await using var db = new MySqlConnection(mysql);
        await db.OpenAsync();
        await using var tx = await db.BeginTransactionAsync();
        using var header = new MySqlCommand("""
            INSERT INTO matches (match_id, map_id, outcome, finished_utc)
            VALUES (@id, @map, @outcome, @time)
            """, db, tx);
        header.Parameters.AddWithValue("@id", match.MatchId);
        header.Parameters.AddWithValue("@map", match.MapId);
        header.Parameters.AddWithValue("@outcome", match.Outcome);
        header.Parameters.AddWithValue("@time", match.FinishedUtc);
        try { await header.ExecuteNonQueryAsync(); }
        catch (MySqlException e) when (e.Number == 1062)
        {
            await tx.RollbackAsync();
            return;
        }
        foreach (var player in match.Results)
        {
            using var result = new MySqlCommand("""
                INSERT INTO match_results (match_id, player_id, nickname, character_id, placement, kills, remaining_hp, points, disconnected)
                VALUES (@id, @player, @name, @character, @rank, @kills, @hp, @points, @left)
                """, db, tx);
            result.Parameters.AddWithValue("@id", match.MatchId);
            result.Parameters.AddWithValue("@player", player.Id);
            result.Parameters.AddWithValue("@name", player.Name);
            result.Parameters.AddWithValue("@character", player.Character);
            result.Parameters.AddWithValue("@rank", player.Rank);
            result.Parameters.AddWithValue("@kills", player.Kills);
            result.Parameters.AddWithValue("@hp", player.Hp);
            result.Parameters.AddWithValue("@points", player.Points);
            result.Parameters.AddWithValue("@left", player.Left);
            await result.ExecuteNonQueryAsync();
        }
        await tx.CommitAsync();
    }
}
