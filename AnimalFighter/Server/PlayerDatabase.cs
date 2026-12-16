using System.Security.Cryptography;
using System.Text;
using MySqlConnector;

namespace AnimalFighter;

internal sealed record PlayerAccount(string Key, string Name)
{
    public static string GuestKey(string name)
    {
        var bytes = Encoding.UTF8.GetBytes(name.ToUpperInvariant());
        return "g:" + Convert.ToHexString(SHA256.HashData(bytes))[..32];
    }
}

internal sealed class PlayerDatabase(string connectionString)
{
    private const int Iterations = 600_000;

    internal static string HashPassword(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);
        return $"pbkdf2-sha256${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    internal static bool Verify(string password, string stored)
    {
        string[] parts = stored.Split('$');
        if (parts.Length != 4 || parts[0] != "pbkdf2-sha256" || !int.TryParse(parts[1], out int count)
            || count is < 1 or > 2_000_000) return false;
        try
        {
            var expected = Convert.FromBase64String(parts[3]);
            var salt = Convert.FromBase64String(parts[2]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, count, HashAlgorithmName.SHA256, 32);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException) { return false; }
    }

    public async Task<PlayerAccount?> SignInAsync(string username, string password, string nickname, bool register)
    {
        await using var db = new MySqlConnection(connectionString);
        await db.OpenAsync();
        if (register)
        {
            var account = new PlayerAccount("u:" + Guid.NewGuid().ToString("N"), nickname);
            using var insert = new MySqlCommand("""
                INSERT INTO players(player_id, username, password_hash, nickname, created_utc)
                VALUES (@id, @user, @hash, @name, UTC_TIMESTAMP(6))
                """, db);
            insert.Parameters.AddWithValue("@id", account.Key);
            insert.Parameters.AddWithValue("@user", username);
            insert.Parameters.AddWithValue("@hash", HashPassword(password));
            insert.Parameters.AddWithValue("@name", account.Name);
            await insert.ExecuteNonQueryAsync();
            return account;
        }

        using var select = new MySqlCommand("SELECT player_id, nickname, password_hash FROM players WHERE username=@user", db);
        select.Parameters.AddWithValue("@user", username);
        await using var reader = await select.ExecuteReaderAsync();
        if (!await reader.ReadAsync() || !Verify(password, reader.GetString(2))) return null;
        return new PlayerAccount(reader.GetString(0), reader.GetString(1));
    }

    public async Task SaveAsync(MatchRecord match)
    {
        await using var db = new MySqlConnection(connectionString);
        await db.OpenAsync();
        await using var tx = await db.BeginTransactionAsync();
        using var header = new MySqlCommand("""
            INSERT INTO matches (match_id, map_id, outcome, started_utc, finished_utc, end_reason)
            VALUES (@id, @map, @outcome, @start, @time, @reason)
            """, db, tx);
        header.Parameters.AddWithValue("@id", match.MatchId);
        header.Parameters.AddWithValue("@map", match.MapId);
        header.Parameters.AddWithValue("@outcome", match.Outcome);
        header.Parameters.AddWithValue("@start", match.StartedUtc);
        header.Parameters.AddWithValue("@time", match.FinishedUtc);
        header.Parameters.AddWithValue("@reason", match.EndReason);
        try { await header.ExecuteNonQueryAsync(); }
        catch (MySqlException e) when (e.Number == 1062)
        {
            await tx.RollbackAsync();
            return;
        }
        foreach (var player in match.Results)
        {
            string key = match.KeyFor(player.Id);
            using var result = new MySqlCommand("""
                INSERT INTO match_players (match_id, player_id, player_key, account_id, character_id, slot, joined_utc)
                VALUES (@id, @player, @key, (SELECT player_id FROM players WHERE player_id=@key), @character, @slot, @start);
                INSERT INTO match_results (match_id, player_id, nickname, character_id, placement, kills, remaining_hp,
                                           points, disconnected, out_tick, elimination_order)
                VALUES (@id, @player, @name, @character, @rank, @kills, @hp, @points, @left, @tick, @elimination)
                """, db, tx);
            result.Parameters.AddWithValue("@id", match.MatchId);
            result.Parameters.AddWithValue("@player", player.Id);
            result.Parameters.AddWithValue("@key", key);
            result.Parameters.AddWithValue("@slot", player.Slot == 0 ? null : player.Slot);
            result.Parameters.AddWithValue("@start", match.StartedUtc);
            result.Parameters.AddWithValue("@name", player.Name);
            result.Parameters.AddWithValue("@character", player.Character);
            result.Parameters.AddWithValue("@rank", player.Rank);
            result.Parameters.AddWithValue("@kills", player.Kills);
            result.Parameters.AddWithValue("@hp", player.Hp);
            result.Parameters.AddWithValue("@points", player.Points);
            result.Parameters.AddWithValue("@left", player.Left);
            result.Parameters.AddWithValue("@tick", player.OutTick < 0 ? null : player.OutTick);
            result.Parameters.AddWithValue("@elimination", player.EliminationOrder == 0 ? null : player.EliminationOrder);
            await result.ExecuteNonQueryAsync();
        }
        await tx.CommitAsync();
    }
}
