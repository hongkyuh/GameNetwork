using System.Net;
using System.Net.Sockets;

namespace AnimalFighter;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        const string usage = "AnimalFighter.Server [--players 2|4] [--map plain|zone] [--bind IPv4] [--tcp 7777] [--udp 7778] [--data 폴더]";
        if (args.Contains("--help"))
        {
            Console.WriteLine(usage);
            return 0;
        }
        try
        {
            int players = 2, tcp = 7777, udp = 7778;
            IPAddress bind = IPAddress.Any;
            string map = "plain", data = Path.Combine(AppContext.BaseDirectory, "data");
            for (int i = 0; i < args.Length; i += 2)
            {
                if (i + 1 >= args.Length) throw new ArgumentException(usage);
                string value = args[i + 1];
                switch (args[i])
                {
                    case "--players" when value is "2" or "4": players = int.Parse(value); break;
                    case "--map" when value is "plain" or "zone": map = value; break;
                    case "--bind" when IPAddress.TryParse(value, out var address) && address.AddressFamily == AddressFamily.InterNetwork:
                        bind = address; break;
                    case "--tcp" when ValidPort(value, out var tcpPort): tcp = tcpPort; break;
                    case "--udp" when ValidPort(value, out var udpPort): udp = udpPort; break;
                    case "--data" when !string.IsNullOrWhiteSpace(value): data = Path.GetFullPath(value); break;
                    default: throw new ArgumentException(usage);
                }
            }

            using var stop = new CancellationTokenSource();
            Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
            var server = new GameServer(players, map, new ResultStore(data));
            await server.RunAsync(bind, tcp, udp, stop.Token);
            return 0;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or SocketException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static bool ValidPort(string value, out int port) =>
        int.TryParse(value, out port) && port is >= 1 and <= 65535;
}
