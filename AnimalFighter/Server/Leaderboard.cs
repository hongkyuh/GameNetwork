using StackExchange.Redis;

namespace AnimalFighter;

internal sealed record RankEntry(string Name, long Rank, long Points, bool Guest, bool IsMe);
internal sealed record Standings(RankEntry[] Top, RankEntry? Mine);

internal sealed class Leaderboard : IDisposable
{
    private const string Scores = "af:scores", Names = "af:names", Applied = "af:matches";
    private readonly Lazy<Task<ConnectionMultiplexer>> connection;
    private readonly HashSet<string> uploaded = [];

    public Leaderboard(string address)
    {
        var options = ConfigurationOptions.Parse(address);
        options.AbortOnConnectFail = false;
        options.ConnectRetry = 1;
        options.BacklogPolicy = BacklogPolicy.FailFast;
        connection = new(() => ConnectionMultiplexer.ConnectAsync(options));
    }

    public async Task CheckCacheAsync()
    {
        var db = (await connection.Value).GetDatabase();
        if (uploaded.Count > 0 && !await db.KeyExistsAsync(Applied)) uploaded.Clear();
    }

    public bool Contains(string id) => uploaded.Contains(id);

    public async Task SaveAsync(MatchRecord match)
    {
        // 경기 번호 확인과 점수 갱신을 한 번에 처리한다. 응답이 유실돼도 재시도할 수 있다.
        const string update = """
            if redis.call('SADD', KEYS[1], ARGV[1]) == 0 then return 0 end
            for i = 2, #ARGV, 3 do
                redis.call('HSET', KEYS[2], ARGV[i], ARGV[i+1])
                redis.call('ZINCRBY', KEYS[3], ARGV[i+2], ARGV[i])
            end
            return 1
            """;
        var db = (await connection.Value).GetDatabase();
        List<RedisValue> args = [match.MatchId];
        foreach (var player in match.Results)
        {
            args.Add(match.KeyFor(player.Id));
            args.Add(player.Name);
            args.Add(player.Points);
        }
        await db.ScriptEvaluateAsync(update, [Applied, Names, Scores], args.ToArray());
        uploaded.Add(match.MatchId);
    }

    public async Task<Standings> ReadAsync(string key, string name)
    {
        var db = (await connection.Value).GetDatabase();
        var snapshot = db.CreateTransaction();
        var top = snapshot.SortedSetRangeByRankWithScoresAsync(Scores, 0, 9, Order.Descending);
        var rank = snapshot.SortedSetRankAsync(Scores, key, Order.Descending);
        var points = snapshot.SortedSetScoreAsync(Scores, key);
        if (!await snapshot.ExecuteAsync()) throw new InvalidOperationException("순위 조회 실패");
        var rows = await top;
        if (rows.Length == 0) return new Standings([], null);
        var names = await db.HashGetAsync(Names, rows.Select(x => x.Element).ToArray());
        var entries = rows.Select((row, i) => new RankEntry(names[i].ToString(), i + 1, (long)row.Score,
            row.Element.ToString().StartsWith("g:"), row.Element == key)).ToArray();
        var mine = await rank is long index && await points is double score
            ? new RankEntry(name, index + 1, (long)score, key.StartsWith("g:"), true) : null;
        return new Standings(entries, mine);
    }

    public void Dispose()
    {
        if (connection.IsValueCreated && connection.Value.IsCompletedSuccessfully)
            connection.Value.Result.Dispose();
    }
}
