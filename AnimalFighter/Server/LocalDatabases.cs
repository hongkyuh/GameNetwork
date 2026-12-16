using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using MongoDB.Bson;
using MongoDB.Driver;
using MySqlConnector;
using StackExchange.Redis;

namespace AnimalFighter;

// 실습 PC용 실행 모드. 설치된 MySQL 서비스와 분리된 데이터 폴더와 빈 포트를 쓴다.
internal sealed class LocalDatabases : IAsyncDisposable
{
    private readonly List<(Process Process, Func<Task> Stop)> processes = [];
    private readonly string root;
    private readonly FileStream instanceLock;
    public Dictionary<string, string> Settings { get; } = [];

    public LocalDatabases(string data)
    {
        root = Directory.CreateDirectory(Path.Combine(data, "local-db")).FullName;
        instanceLock = new FileStream(Path.Combine(root, "instance.lock"), FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);
    }

    public async Task StartAsync(string tools, CancellationToken ct)
    {
        string mysql = Path.Combine(tools, "mysqld.exe");
        if (!File.Exists(mysql))
            mysql = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "MySQL", "MySQL Server 8.4", "bin", "mysqld.exe");
        string redis = Path.Combine(tools, "redis-server.exe");
        string mongo = Path.Combine(tools, "mongod.exe");
        foreach (string path in new[] { mysql, redis, mongo })
            if (!File.Exists(path)) throw new FileNotFoundException($"DB 실행 파일을 찾을 수 없습니다. {path}");

        await StartMySqlAsync(mysql, ct);
        await StartRedisAsync(redis, ct);
        await StartMongoAsync(mongo, ct);
        Console.WriteLine("로컬 DB 준비 완료. 종료 시 Q와 Enter를 누르세요.");
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private Process Launch(string exe, params string[] arguments)
    {
        var info = new ProcessStartInfo(exe) { WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true };
        foreach (var arg in arguments) info.ArgumentList.Add(arg);
        return Process.Start(info) ?? throw new IOException($"{Path.GetFileName(exe)} 실행 실패");
    }

    private async Task WaitAsync(Process process, int port, Func<Task> shutdown, CancellationToken ct)
    {
        processes.Add((process, shutdown));
        for (int attempt = 0; attempt < 200; attempt++)
        {
            if (process.HasExited) break;
            using var socket = new TcpClient();
            try
            {
                await socket.ConnectAsync(IPAddress.Loopback, port, ct);
                return;
            }
            catch (SocketException) { await Task.Delay(100, ct); }
        }
        throw new IOException($"DB 시작 실패. 로그 폴더를 확인하세요. {root}");
    }

    private static string Password() => "Af9!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(24));

    private async Task StartMySqlAsync(string exe, CancellationToken ct)
    {
        int port = FreePort();
        string folder = Directory.CreateDirectory(Path.Combine(root, "mysql")).FullName;
        string[] options = ["--no-defaults", "--basedir=" + Path.GetDirectoryName(Path.GetDirectoryName(exe)),
            "--datadir=./mysql", "--bind-address=127.0.0.1", "--port=" + port, "--mysqlx=OFF",
            "--skip-log-bin", "--innodb-buffer-pool-size=48M", "--log-error=mysql.log"];
        if (!Directory.EnumerateFileSystemEntries(folder).Any())
        {
            Console.WriteLine("로컬 MySQL을 처음 준비하고 있습니다.");
            using var init = Launch(exe, [.. options, "--initialize"]);
            await init.WaitForExitAsync();
            if (init.ExitCode != 0) throw new IOException($"MySQL 초기화 실패. {folder}의 mysql.log를 확인하세요.");
        }
        string admin = Password(), game = Password();
        string initFile = Path.Combine(folder, $"startup-{Guid.NewGuid():N}.sql");
        string server = $"Server=127.0.0.1;Port={port};Connection Timeout=3;Default Command Timeout=5;";
        string setup = server + $"User ID=af_setup;Password={admin};Pooling=false;Allow User Variables=true";
        try
        {
            await File.WriteAllTextAsync(initFile, $"""
                CREATE USER IF NOT EXISTS 'af_setup'@'127.0.0.1' IDENTIFIED BY '{admin}';
                ALTER USER 'af_setup'@'127.0.0.1' IDENTIFIED BY '{admin}';
                GRANT ALL ON animal_fighter.* TO 'af_setup'@'127.0.0.1';
                GRANT SHUTDOWN ON *.* TO 'af_setup'@'127.0.0.1';
                CREATE USER IF NOT EXISTS 'af_game'@'127.0.0.1' IDENTIFIED BY '{game}';
                ALTER USER 'af_game'@'127.0.0.1' IDENTIFIED BY '{game}';
                GRANT SELECT, INSERT, UPDATE ON animal_fighter.* TO 'af_game'@'127.0.0.1';
                """, ct);
            var process = Launch(exe, [.. options, "--init-file=" + Path.GetFileName(initFile)]);
            await WaitAsync(process, port, async () =>
            {
                await using var db = new MySqlConnection(setup);
                await db.OpenAsync();
                await new MySqlCommand("SHUTDOWN", db).ExecuteNonQueryAsync();
            }, ct);
            await using var conn = new MySqlConnection(setup);
            await conn.OpenAsync(ct);
            string schema = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "sql", "schema.sql"), ct);
            using var command = new MySqlCommand(schema, conn);
            await command.ExecuteNonQueryAsync(ct);
            Settings["MySql"] = server + $"Database=animal_fighter;User ID=af_game;Password={game};Pooling=false";
        }
        finally { File.Delete(initFile); }
    }

    private async Task StartRedisAsync(string exe, CancellationToken ct)
    {
        int port = FreePort();
        string password = Password();
        string file = Path.Combine(root, $"redis-{Guid.NewGuid():N}.conf");
        string address = $"127.0.0.1:{port},password={password},connectTimeout=2000,asyncTimeout=3000";
        try
        {
            await File.WriteAllTextAsync(file, $"bind 127.0.0.1\nport {port}\nrequirepass {password}\nappendonly yes\nlogfile redis.log\n", ct);
            var process = Launch(exe, Path.GetFileName(file));
            await WaitAsync(process, port, async () =>
            {
                using var admin = await ConnectionMultiplexer.ConnectAsync(address + ",allowAdmin=true");
                admin.GetServer("127.0.0.1", port).Shutdown(ShutdownMode.Always);
            }, ct);
            using var redis = await ConnectionMultiplexer.ConnectAsync(address);
            await redis.GetDatabase().PingAsync();
            Settings["Redis"] = address;
        }
        finally { File.Delete(file); }
    }

    private async Task StartMongoAsync(string exe, CancellationToken ct)
    {
        int port = FreePort();
        string folder = Directory.CreateDirectory(Path.Combine(root, "mongo")).FullName;
        string address = $"mongodb://127.0.0.1:{port}/animal_fighter?serverSelectionTimeoutMS=3000";
        var process = Launch(exe, "--bind_ip", "127.0.0.1", "--port", port.ToString(),
            "--dbpath", folder, "--wiredTigerCacheSizeGB", "0.25", "--logpath", Path.Combine(root, "mongo.log"), "--logappend");
        await WaitAsync(process, port, async () =>
        {
            using var client = new MongoClient(address);
            var db = client.GetDatabase("admin");
            var status = await db.RunCommandAsync<BsonDocument>(new BsonDocument("serverStatus", 1));
            if (status["pid"].ToInt32() == process.Id)
                await db.RunCommandAsync<BsonDocument>(new BsonDocument("shutdown", 1));
        }, ct);
        using var check = new MongoClient(address);
        await check.GetDatabase("animal_fighter").RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1), cancellationToken: ct);
        Settings["Mongo"] = address;
    }

    public async ValueTask DisposeAsync()
    {
        await Task.WhenAll(processes.Select(async entry =>
        {
            using var process = entry.Process;
            if (process.HasExited) return;
            try { await entry.Stop().WaitAsync(TimeSpan.FromSeconds(6)); }
            catch (Exception) { /* 종료 요청 직후 DB가 연결을 먼저 닫을 수 있다. */ }
            try { await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(12)); }
            catch (TimeoutException)
            {
                Console.Error.WriteLine($"로컬 DB 종료 시간 초과 ({process.ProcessName})");
                process.Kill();
                await process.WaitForExitAsync();
            }
        }));
        instanceLock.Dispose();
    }
}
