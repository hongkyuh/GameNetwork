using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Channels;

namespace AnimalFighter;

internal sealed class GameServer(int minimumPlayers, int roomCapacity, ResultStore store)
{
    private sealed class Room(int id)
    {
        public int Id { get; } = id;
        public List<Client> Members { get; } = [];
        public Client Host => Members[0];
        public MapInfo? SelectedMap;
        public MapInfo Map => SelectedMap ?? Match.Plain;
        public Match? Game;
    }

    private sealed class Client(int id, TcpClient tcp)
    {
        public int Id { get; } = id;
        public string Token { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        public TcpClient Tcp { get; } = tcp;
        public string Name = "";
        public string PlayerKey = "";
        public string Character = "fox";
        public int Slot;
        public Room? Room;
        public bool Ready;
        public IPEndPoint? Endpoint;
        public int LastSequence = -1;
        public Channel<byte[]> Outbox { get; } = Channel.CreateBounded<byte[]>(64);

        public void Send(byte[] packet)
        {
            if (!Outbox.Writer.TryWrite(packet)) Tcp.Dispose();
        }
    }

    private readonly object gate = new();
    private readonly Dictionary<int, Client> clients = [];
    private readonly List<Room> rooms = [];
    private readonly Channel<Match> completed = Channel.CreateUnbounded<Match>();
    private int nextClient, nextRoom;

    public async Task RunAsync(IPAddress bind, int tcpPort, int udpPort, CancellationToken stop)
    {
        using var running = CancellationTokenSource.CreateLinkedTokenSource(stop);
        using var udp = new UdpClient(new IPEndPoint(bind, udpPort));
        var listener = new TcpListener(bind, tcpPort);
        listener.Start();
        Console.WriteLine($"애니멀 파이터 | TCP {tcpPort}, UDP {udpPort} | 최소 {minimumPlayers}명, 정원 {roomCapacity}명");
        using var syncStop = new CancellationTokenSource();
        var uploads = store.SynchronizeAsync(syncStop.Token);
        var saves = SaveResultsAsync();
        var loops = new[] { AcceptAsync(listener, running.Token), ReceiveInputsAsync(udp, running.Token), TickAsync(udp, running.Token) };
        try
        {
            var ended = await Task.WhenAny(loops);
            await ended;
        }
        catch (OperationCanceledException) when (running.IsCancellationRequested) { }
        finally
        {
            running.Cancel();
            listener.Stop();
            lock (gate)
                foreach (var peer in clients.Values) peer.Tcp.Dispose();
            try { await Task.WhenAll(loops); }
            catch (OperationCanceledException) when (running.IsCancellationRequested) { }
            finally
            {
                completed.Writer.TryComplete();
                await saves;
                syncStop.Cancel();
                await uploads;
            }
        }
    }

    private async Task AcceptAsync(TcpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var tcp = await listener.AcceptTcpClientAsync(ct);
            tcp.NoDelay = true;
            var peer = new Client(++nextClient, tcp);
            lock (gate) clients.Add(peer.Id, peer);
            _ = ServeAsync(peer, ct);
        }
    }

    private async Task ServeAsync(Client peer, CancellationToken ct)
    {
        Task writer = Task.CompletedTask;
        try
        {
            var stream = peer.Tcp.GetStream();
            writer = WriteAsync(peer, stream, ct);
            while (!ct.IsCancellationRequested)
            {
                var packet = await PacketHelper.ReceiveAsync(stream, ct);
                if (packet == null) break;
                if (packet.Type is "profile" or "timeline")
                {
                    lock (gate)
                        if (peer.Room is not { Game: null }) continue;
                    var profile = packet.Type == "profile" ? await store.ProfileAsync(peer.PlayerKey, peer.Name)
                        : await store.TimelineAsync(peer.PlayerKey, packet.MatchId);
                    peer.Send(PacketHelper.Frame(profile));
                    continue;
                }
                PlayerAccount? account = null;
                if (packet.Type == "join" && peer.Room == null &&
                    (packet.Register || !string.IsNullOrEmpty(packet.LoginId) || !string.IsNullOrEmpty(packet.Password)))
                {
                    if (!IsLocal(peer.Tcp))
                    {
                        Error(peer, "계정은 서버와 같은 PC에서만 사용할 수 있습니다.");
                        continue;
                    }
                    var login = await store.AuthenticateAsync(packet);
                    if (login.Account == null)
                    {
                        Error(peer, login.Error);
                        continue;
                    }
                    account = login.Account;
                }
                lock (gate) HandleRequest(peer, packet, account);
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or SocketException or JsonException or OperationCanceledException) { }
        finally
        {
            peer.Outbox.Writer.TryComplete();
            peer.Tcp.Dispose();
            lock (gate) Leave(peer);
            await writer;
        }
    }

    private static async Task WriteAsync(Client peer, NetworkStream stream, CancellationToken ct)
    {
        try
        {
            await foreach (var packet in peer.Outbox.Reader.ReadAllAsync(ct))
                await stream.WriteAsync(packet, ct);
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or SocketException or OperationCanceledException)
        {
            peer.Tcp.Dispose();
        }
    }

    private static bool IsLocal(TcpClient tcp) =>
        tcp.Client.RemoteEndPoint is IPEndPoint remote && IPAddress.IsLoopback(remote.Address);

    private void HandleRequest(Client peer, Wire packet, PlayerAccount? account)
    {
        if (packet.Type == "join" && peer.Room == null)
        {
            var name = account?.Name ?? (packet.Name ?? "").Trim();
            if (name.Length is < 1 or > 20 || name.Any(char.IsControl))
            {
                Error(peer, "닉네임은 1~20자로 입력해 주세요.");
                return;
            }
            if (clients.Values.Any(other => string.Equals(other.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                Error(peer, "이미 접속 중인 닉네임입니다.");
                return;
            }
            var room = rooms.FirstOrDefault(r => r.Game == null && r.Members.Count < roomCapacity);
            if (room == null)
            {
                room = new Room(++nextRoom);
                rooms.Add(room);
            }
            peer.Name = name;
            peer.PlayerKey = account?.Key ?? PlayerAccount.GuestKey(name);
            peer.Room = room;
            // 먼저 들어온 사람이 나가도 남은 사람의 번호는 바뀌지 않는다.
            peer.Slot = Enumerable.Range(1, roomCapacity).First(slot => room.Members.All(p => p.Slot != slot));
            room.Members.Add(peer);
            peer.Send(PacketHelper.Frame(new { Type = "welcome", peer.Id, peer.Name, peer.Token, Maps = Match.AvailableMaps }));
            RoomState(room);
            return;
        }
        if (peer.Room is not { Game: null } waiting) return;
        if (packet.Type == "selectMap")
        {
            if (waiting.Host != peer)
            {
                Error(peer, "방장만 맵을 선택할 수 있습니다.");
                return;
            }
            if (peer.Ready)
            {
                Error(peer, "준비를 취소한 뒤 맵을 선택하세요.");
                return;
            }
            var selected = Match.FindMap(packet.MapId);
            if (selected == null)
            {
                Error(peer, "선택할 수 없는 맵입니다.");
                return;
            }
            if (selected.Id != waiting.Map.Id)
            {
                foreach (var member in waiting.Members) member.Ready = false;
            }
            waiting.SelectedMap = selected;
            RoomState(waiting);
            return;
        }
        if (packet.Type == "select")
        {
            if (peer.Ready)
            {
                Error(peer, "준비를 취소한 뒤 캐릭터를 바꿀 수 있습니다.");
                return;
            }
            if (!Match.IsCharacter(packet.Character))
            {
                Error(peer, "선택할 수 없는 캐릭터입니다.");
                return;
            }
            peer.Character = packet.Character;
            RoomState(waiting);
            return;
        }
        if (packet.Type != "ready") return;
        if (peer.Ready == packet.Ready) return;
        peer.Ready = packet.Ready;
        RoomState(waiting);
        if (waiting.Members.Count < minimumPlayers || !waiting.Members.All(p => p.Ready)) return;

        var roster = waiting.Members.Select(p => (p.Id, p.Name, p.Character, p.Slot)).ToList();
        var match = new Match(Guid.NewGuid().ToString("N"), roster, waiting.Map.Id);
        match.BeginCountdown();
        waiting.Game = match;
        foreach (var member in waiting.Members)
        {
            match.PlayerIds.Add(member.Id, member.PlayerKey);
            member.Endpoint = null;
            member.LastSequence = -1;
        }
        SendStart(waiting, match);
    }

    private static void SendStart(Room room, Match match)
    {
        Broadcast(room, new
        {
            Type = match.Countdown > 0 ? "countdown" : "start", RoomId = room.Id, match.Countdown, match.MatchId, match.MapId, match.Tick,
            match.Remaining, match.Players, match.SafeRadius, match.Obstacles, match.Items, match.Ice
        });
        if (match.Countdown == 0)
            Console.WriteLine($"[시작] 방 {room.Id}, {match.MatchId}, {room.Members.Count}명");
    }

    private void Leave(Client peer)
    {
        clients.Remove(peer.Id);
        if (peer.Room is not { } room) return;
        room.Members.Remove(peer);
        if (room.Game is { Countdown: > 0 } pending)
        {
            room.Game = null;
            Broadcast(room, new { Type = "cancelStart", pending.MatchId, Message = "참가자가 나가 시작이 취소됐습니다." });
        }
        if (room.Game != null)
        {
            // 시작 명단은 Match가 보관한다. 접속을 끊은 사람도 결과에 남는다.
            room.Game.Disconnect(peer.Id);
        }
        else if (room.Members.Count == 0) rooms.Remove(room);
        else
        {
            foreach (var member in room.Members) member.Ready = false;
            RoomState(room);
        }
    }

    private void RoomState(Room room) => Broadcast(room, new
    {
        Type = "room", RoomId = room.Id, Required = minimumPlayers, Capacity = roomCapacity,
        HostId = room.Host.Id, MapId = room.Map.Id, MapConfirmed = room.SelectedMap != null,
        Players = room.Members.Select(p => new { p.Id, p.Slot, p.Name, p.Character, p.Ready }).ToArray()
    });

    private static void Error(Client peer, string message) =>
        peer.Send(PacketHelper.Frame(new { Type = "error", Message = message }));

    private static void Broadcast(Room room, object message)
    {
        var frame = PacketHelper.Frame(message);
        foreach (var peer in room.Members) peer.Send(frame);
    }

    private async Task ReceiveInputsAsync(UdpClient udp, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            UdpReceiveResult input;
            try { input = await udp.ReceiveAsync(ct); }
            catch (SocketException ex) when (ex.SocketErrorCode == SocketError.ConnectionReset) { continue; }
            if (input.Buffer.Length > 2048) continue;
            Wire? packet;
            try { packet = JsonSerializer.Deserialize<Wire>(input.Buffer, PacketHelper.Json); }
            catch (JsonException) { continue; }
            if (packet?.Type != "input") continue;
            lock (gate)
            {
                if (!clients.TryGetValue(packet.Id, out var peer) || peer.Token != packet.Token ||
                    peer.Room?.Game is not { Countdown: 0 } game || packet.MatchId != game.MatchId || packet.Seq <= peer.LastSequence) continue;
                peer.Endpoint = input.RemoteEndPoint;
                peer.LastSequence = packet.Seq;
                game.Input(peer.Id, packet.Seq, Math.Sign(packet.Dx), Math.Sign(packet.Dy), packet.Fire);
            }
        }
    }

    private async Task TickAsync(UdpClient udp, CancellationToken ct)
    {
        using var clock = new PeriodicTimer(TimeSpan.FromSeconds(1d / 30));
        while (await clock.WaitForNextTickAsync(ct))
        {
            var snapshots = new List<(byte[] Data, IPEndPoint Endpoint)>();
            lock (gate)
            {
                foreach (var room in rooms.ToArray())
                {
                    if (room.Game is not { } game) continue;
                    int before = game.Countdown;
                    game.Step();
                    if (before > 0)
                    {
                        if (before != game.Countdown) SendStart(room, game);
                        continue;
                    }
                    if (game.PickupsThisTick.Count > 0)
                        Broadcast(room, new { Type = "pickup", game.MatchId, game.Tick, Pickups = game.PickupsThisTick });
                    if (game.HitsThisTick.Count > 0 || game.EliminationsThisTick.Count > 0)
                        Broadcast(room, new { Type = "hit", game.MatchId, game.Tick,
                            Hits = game.HitsThisTick, Eliminations = game.EliminationsThisTick });
                    if (game.Finished)
                    {
                        Finish(room, game);
                        continue;
                    }
                    var data = JsonSerializer.SerializeToUtf8Bytes(new
                    {
                        Type = "state", game.MatchId, game.MapId, game.Tick, game.Remaining, game.Sudden,
                        game.SafeRadius, game.Train, game.Ice, game.Players, game.Bullets, game.Items
                    }, PacketHelper.Json);
                    foreach (var peer in room.Members)
                        if (peer.Endpoint != null) snapshots.Add((data, peer.Endpoint));
                }
            }
            foreach (var (data, endpoint) in snapshots)
            {
                try { await udp.SendAsync(data.AsMemory(), endpoint, ct); }
                catch (SocketException) { }
            }
        }
    }

    private void Finish(Room room, Match game)
    {
        completed.Writer.TryWrite(game);
        Broadcast(room, new { Type = "end", game.MatchId, game.Outcome, game.Results, game.Ice, game.SafeRadius, game.Remaining });
        Console.WriteLine($"[종료] 방 {room.Id}, {game.MatchId}, {game.Outcome}");
        room.Game = null;
        foreach (var peer in room.Members) peer.Ready = false;
        if (room.Members.Count == 0) rooms.Remove(room);
        else RoomState(room);
    }

    private async Task SaveResultsAsync()
    {
        await foreach (var game in completed.Reader.ReadAllAsync())
        {
            try { await store.SaveAsync(game); }
            catch (Exception ex) { Console.Error.WriteLine($"[전적 저장 실패] {game.MatchId}: {ex.Message}"); }
        }
    }
}
