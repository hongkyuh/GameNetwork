using MongoDB.Bson;
using MongoDB.Driver;

namespace AnimalFighter;

internal sealed record RecentMatch(string MatchId, string MapId, string Outcome, long FinishedUnix,
    int Rank, int Kills, int Points, bool Left);

internal sealed class MatchArchive : IDisposable
{
    private readonly MongoClient client;
    private readonly IMongoCollection<BsonDocument> matches;
    private bool indexed;

    public MatchArchive(string address)
    {
        var url = new MongoUrl(address);
        var settings = MongoClientSettings.FromUrl(url);
        settings.ServerSelectionTimeout = TimeSpan.FromSeconds(3);
        settings.ConnectTimeout = TimeSpan.FromSeconds(3);
        settings.SocketTimeout = TimeSpan.FromSeconds(5);
        client = new MongoClient(settings);
        matches = client.GetDatabase(url.DatabaseName ?? "animal_fighter").GetCollection<BsonDocument>("match_logs");
    }

    internal static BsonDocument Document(MatchRecord match)
    {
        var players = new BsonArray();
        foreach (var p in match.Results)
        {
            players.Add(new BsonDocument
            {
                { "playerId", match.KeyFor(p.Id) }, { "name", p.Name }, { "slot", p.Slot },
                { "character", p.Character }, { "rank", p.Rank }, { "kills", p.Kills },
                { "hp", p.Hp }, { "points", p.Points }, { "left", p.Left },
                { "eliminationOrder", p.EliminationOrder }
            });
        }
        var events = new BsonArray();
        foreach (var e in match.Events ?? [])
        {
            var row = new BsonDocument { { "timeUtc", e.TimeUtc }, { "tick", e.Tick }, { "kind", e.Kind } };
            if (e.Player is int id) row["playerId"] = match.KeyFor(id);
            if (e.Attacker is int source) row["attackerId"] = match.KeyFor(source);
            if (e.Damage is int damage) row["damage"] = damage;
            if (e.Hp is int hp) row["hp"] = hp;
            if (e.Cause != null) row["cause"] = e.Cause;
            if (e.Item != null) row["item"] = e.Item;
            if (e.Heal is int heal) row["heal"] = heal;
            events.Add(row);
        }
        return new BsonDocument
        {
            { "_id", match.MatchId }, { "mapId", match.MapId }, { "outcome", match.Outcome },
            { "startedUtc", BsonValue.Create(match.StartedUtc) }, { "finishedUtc", match.FinishedUtc },
            { "endReason", BsonValue.Create(match.EndReason) }, { "ticksPerSecond", Match.TicksPerSecond },
            { "players", players }, { "events", events }
        };
    }

    public async Task SaveAsync(MatchRecord match)
    {
        if (!indexed)
        {
            var keys = Builders<BsonDocument>.IndexKeys.Ascending("players.playerId").Descending("finishedUtc");
            await matches.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(keys));
            indexed = true;
        }
        var filter = Builders<BsonDocument>.Filter.Eq("_id", match.MatchId);
        await matches.ReplaceOneAsync(filter, Document(match), new ReplaceOptions { IsUpsert = true });
    }

    public async Task<RecentMatch[]> RecentAsync(string key)
    {
        var filter = Builders<BsonDocument>.Filter.Eq("players.playerId", key);
        var docs = await matches.Find(filter).SortByDescending(x => x["finishedUtc"])
            .Limit(5).Project(Builders<BsonDocument>.Projection.Exclude("events")).ToListAsync();
        return docs.Select(doc =>
        {
            var p = doc["players"].AsBsonArray.First(player => player["playerId"].AsString == key);
            return new RecentMatch(doc["_id"].AsString, doc["mapId"].AsString, doc["outcome"].AsString,
                doc["finishedUtc"].AsBsonDateTime.MillisecondsSinceEpoch / 1000,
                p["rank"].AsInt32, p["kills"].AsInt32, p["points"].AsInt32, p["left"].AsBoolean);
        }).ToArray();
    }

    public async Task<string[]?> TimelineAsync(string key, string matchId)
    {
        var filter = Builders<BsonDocument>.Filter;
        var doc = await matches.Find(filter.Eq("_id", matchId) & filter.Eq("players.playerId", key))
            .FirstOrDefaultAsync();
        return doc == null ? null : Describe(doc);
    }

    internal static string[] Describe(BsonDocument doc)
    {
        var names = doc["players"].AsBsonArray.ToDictionary(p => p["playerId"].AsString, p => p["name"].AsString);
        string Name(string id)
        {
            var name = names.GetValueOrDefault(id, "");
            return name.Length > 10 ? name[..10] + "…" : name;
        }
        return doc["events"].AsBsonArray.Select(value =>
        {
            var e = value.AsBsonDocument;
            int tick = e["tick"].AsInt32;
            int seconds = tick / Match.TicksPerSecond;
            string person = Name(e.GetValue("playerId", "").AsString);
            string source = e.GetValue("cause", "").AsString switch
            {
                "shot" => Name(e["attackerId"].AsString), "train" => "열차", "storm" => "자기장",
                "ice" => "빙판 붕괴", "all_left" => "전원 이탈", "last_alive" => "최후 생존",
                "mutual_elimination" => "동시 탈락", "time_limit" => "시간 만료", _ => ""
            };
            string action = e["kind"].AsString switch
            {
                "hit" => $"{source}  →  {person}    피해 {e["damage"]}    남은 HP {e["hp"]}",
                "elimination" => $"{person} 탈락",
                "disconnect" => $"{person} 접속 종료",
                "sudden_death" => "서든데스 시작",
                "end" => "경기 종료    " + source,
                "pickup" => person + " 획득    " + (e["item"].AsString switch
                {
                    "heal" => $"회복 +{e["heal"]}", "speed" => "가속", "large" => "대형탄", _ => "속사"
                }),
                _ => e["kind"].AsString
            };
            return $"{seconds / 60:00}:{seconds % 60:00}    {tick,4}틱      {action}";
        }).ToArray();
    }

    public void Dispose() => client.Dispose();
}
