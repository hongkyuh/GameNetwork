using StackExchange.Redis;

namespace AnimalFighter;

internal sealed record RankEntry(string Name, long Rank, long Points, bool Guest, bool IsMe, bool Tied);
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
        // 동점자는 같은 순위다. 10번째에서 동점이 잘려도 ID가 작은 사람부터 표시한다.
        const string read = """
            local top = {}
            local leaders = redis.call('ZREVRANGE', KEYS[1], 0, 9, 'WITHSCORES')
            while #top < #leaders / 2 do
                local points = leaders[2 * #top + 2]
                local rank = #top + 1
                local count = redis.call('ZCOUNT', KEYS[1], points, points)
                local ids = redis.call('ZRANGEBYSCORE', KEYS[1], points, points, 'LIMIT', 0, 10 - #top)
                for _, id in ipairs(ids) do
                    local name = redis.call('HGET', KEYS[2], id) or ''
                    table.insert(top, {id, name, rank, points, count})
                end
            end
            local mine = {}
            local score = redis.call('ZSCORE', KEYS[1], ARGV[1])
            if score then
                local rank = redis.call('ZCOUNT', KEYS[1], '(' .. score, '+inf') + 1
                mine = {rank, score, redis.call('ZCOUNT', KEYS[1], score, score)}
            end
            return {top, mine}
            """;
        var result = (RedisResult[])(await db.ScriptEvaluateAsync(read, [Scores, Names], [key]))!;
        var entries = new List<RankEntry>();
        foreach (var item in (RedisResult[])result[0]!)
        {
            var row = (RedisResult[])item!;
            string id = row[0].ToString();
            entries.Add(new(row[1].ToString(), (long)row[2], (long)row[3], id.StartsWith("g:"), id == key, (long)row[4] > 1));
        }
        var me = (RedisResult[])result[1]!;
        var mine = me.Length == 0 ? null :
            new RankEntry(name, (long)me[0], (long)me[1], key.StartsWith("g:"), true, (long)me[2] > 1);
        return new Standings(entries.ToArray(), mine);
    }

    public void Dispose()
    {
        if (connection.IsValueCreated && connection.Value.IsCompletedSuccessfully)
            connection.Value.Result.Dispose();
    }
}
