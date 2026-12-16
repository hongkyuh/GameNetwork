using System.Net;
using System.Net.Sockets;

namespace AnimalFighter;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        const string usage = "AnimalFighter.Server [--players 2|3|4] [--map plain] [--bind IPv4] [--tcp 7777] [--udp 7778] [--data 폴더] [--local-db 도구폴더]\n기본은 2~4명이며, --players를 지정하면 해당 인원으로 고정합니다.";
        if (args.Contains("--help"))
        {
            Console.WriteLine(usage);
            return 0;
        }
        try
        {
            int minimumPlayers = 2, roomCapacity = 4, tcp = 7777, udp = 7778;
            IPAddress bind = IPAddress.Any;
            string data = Path.Combine(AppContext.BaseDirectory, "data");
            string? localTools = null;
            for (int i = 0; i < args.Length; i += 2)
            {
                if (i + 1 >= args.Length) throw new ArgumentException(usage);
                string value = args[i + 1];
                switch (args[i])
                {
                    case "--players" when value is "2" or "3" or "4":
                        minimumPlayers = roomCapacity = int.Parse(value);
                        break;
                    case "--map" when value == Match.Plain.Id: break;
                    case "--bind" when IPAddress.TryParse(value, out var address) && address.AddressFamily == AddressFamily.InterNetwork:
                        bind = address; break;
                    case "--tcp" when ValidPort(value, out var tcpPort): tcp = tcpPort; break;
                    case "--udp" when ValidPort(value, out var udpPort): udp = udpPort; break;
                    case "--data" when !string.IsNullOrWhiteSpace(value): data = Path.GetFullPath(value); break;
                    case "--local-db" when !string.IsNullOrWhiteSpace(value): localTools = Path.GetFullPath(value); break;
                    default: throw new ArgumentException(usage);
                }
            }

            using var stop = new CancellationTokenSource();
            Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
            await using var local = localTools == null ? null : new LocalDatabases(data);
            if (local != null)
            {
                bind = IPAddress.Loopback;
                await local.StartAsync(localTools!, stop.Token);
                _ = Task.Run(() =>
                {
                    while (Console.ReadLine() is string line)
                        if (line.Trim().Equals("q", StringComparison.OrdinalIgnoreCase))
                        {
                            stop.Cancel();
                            break;
                        }
                });
            }
            using var store = new ResultStore(data, local?.Settings);
            var server = new GameServer(minimumPlayers, roomCapacity, store);
            await server.RunAsync(bind, tcp, udp, stop.Token);
            return 0;
        }
        catch (OperationCanceledException) { return 0; }
        catch (Exception ex) when (ex is ArgumentException or IOException or SocketException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"서버 실행 실패 ({ex.GetType().Name}). DB 설정과 로그를 확인하세요.");
            return 1;
        }
    }

    private static bool ValidPort(string value, out int port) =>
        int.TryParse(value, out port) && port is >= 1 and <= 65535;
}
