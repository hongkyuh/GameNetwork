using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
#if UNITY_5_3_OR_NEWER
using UnityEngine;

#else
using System.Text.Json;
#endif
namespace AnimalFighter.Client
{
    [Serializable]
    public class Player
    {
        public const float BuffDurationTicks = 5 * 30;
        public string Character;
        public int Id, Slot, Hp, Dx, Dy;
        public int Kills, ShotTick, ShotDx, ShotDy;
        public int SpeedTicks, RapidTicks, LargeTicks;
        public string Name;
        public float X, Y;
        public bool Alive, Ready, Guarded;
    }

    [Serializable]
    public class Bullet
    {
        public int Id;
        public float X, Y, Radius;
    }

    [Serializable]
    public class Obstacle
    {
        public float X, Y, Size;
    }

    [Serializable]
    public class MapInfo
    {
        public string Id, Name;
        public Obstacle[] Obstacles;
        public (string Rule, string Danger, string Detail) Description
        {
            get
            {
                switch (Id)
                {
                    case FieldArt.Storm: return ("60초부터 계속 축소", "구역 밖 초당 5 피해", "마지막 5초 전역 피해");
                    case IceArt.MapId: return ("8초마다 한 칸 붕괴", "물에 빠지면 탈락", "2초 전 균열 경고");
                    case RailwayArt.MapId: return ("20초마다 10초 통과", "접촉 시 즉시 탈락", "총알은 열차 통과");
                    default: return ($"나무 상자 {Obstacles.Length}개", "상자 뒤로 엄폐", "상자가 총알 차단");
                }
            }
        }

        public string Hint
        {
            get
            {
                switch (Id)
                {
                    case FieldArt.Storm: return "안전 구역이 서든데스부터 계속 줄어듭니다. 마지막 5초는 중앙에서도 초당 체력 5를 잃습니다.";
                    case IceArt.MapId: return "양 끝 열과 정중앙부터 무너집니다. 빙판이 주황색으로 변하면 2초 안에 다른 칸으로 피하세요.";
                    case RailwayArt.MapId: return "열차 진입 3초 전 선로가 빨갛게 변합니다. 열차에 닿으면 즉시 탈락합니다.";
                    default: return null;
                }
            }
        }
    }

    [Serializable]
    public class IceView
    {
        public int BrokenMask, Cracking, Warning;
        public bool IsWater(int cell) => (BrokenMask & (1 << cell)) != 0;
        public int Tile(int cell, bool flash) =>
            cell == Cracking && Warning > 0 ? (flash ? 4 : 3) : cell % 3;
        public string Label(int remaining)
        {
            if (Warning > 0) return $"빙판 붕괴 {Warning}초 전";
            int count = 15;
            for (int i = 0; i < 15; i++)
                if (IsWater(i)) count--;
            return count == 4 ? "최종 빙판 4칸   붕괴 종료" : $"빙판 {count}칸   {(remaining - 1) % 8 + 1}초 뒤 붕괴";
        }
    }

    [Serializable]
    public class TrainView
    {
        public int Warning;
        public float Front, Rear, HalfHeight;
        public bool Visible => HalfHeight > 0 && (Warning > 0 || Front > Rear);
    }

    [Serializable]
    public class Pickup
    {
        public int Id;
        public string Kind;
        public float X, Y;
    }

    [Serializable]
    public class PickupEvent
    {
        public int Id, Amount;
        public string Kind;
        public float X, Y;
    }

    [Serializable]
    public class HitEvent
    {
        public int Id, Damage;
        public int[] Attackers;
        public float X, Y;
        public bool Knockout;
    }

    [Serializable]
    public class Elimination
    {
        public int Id, KillerId;
        public float X, Y;
        public string Cause;
    }

    [Serializable]
    public class Score
    {
        public int Id, Slot, Rank, Kills, Hp, Points, KillPoints, WinBonus;
        public string Name, Character;
        public bool Left;
    }

    [Serializable]
    public class RankEntry
    {
        public string Name;
        public long Rank, Points;
        public bool Guest, IsMe, Tied;
    }

    [Serializable]
    public class RecentMatch
    {
        public string MatchId, MapId, Outcome;
        public long FinishedUnix;
        public int Rank, Kills, Points;
        public bool Left;
        public string Summary(MapInfo[] maps)
        {
            string date = DateTimeOffset.FromUnixTimeSeconds(FinishedUnix).LocalDateTime.ToString("MM/dd HH:mm");
            string map = Array.Find(maps, m => m.Id == MapId)?.Name ?? MapId;
            string result = Left ? "이탈" : Outcome == "VOID" ? "무효" :
                Rank == 1 && Outcome == "DRAW" ? "무승부" : Rank + "위";
            return $"{date}    {map}    {result}";
        }
    }

    public enum EntryMode { Guest, Login, Register }

    [Serializable]
    public class Packet
    {
        public string Type, Name, Token, MatchId, MapId, Outcome, Message, Character;
        public string LoginId, Password;
        public bool Register, RankOnline, HistoryOnline;
        public RankEntry[] Top;
        public RankEntry Mine;
        public RecentMatch[] Recent;
        public string[] EventLines;
        public int Id, Seq, Dx, Dy, Tick, Remaining, Required, Capacity, HostId, Countdown;
        public bool Ready, Fire, Sudden, MapConfirmed;
        public MapInfo[] Maps;
        public TrainView Train;
        public IceView Ice;
        public float SafeRadius;
        public Player[] Players;
        public Bullet[] Bullets;
        public Obstacle[] Obstacles;
        public Pickup[] Items;
        public PickupEvent[] Pickups;
        public HitEvent[] Hits;
        public Elimination[] Eliminations;
        public Score[] Results;
#if UNITY_5_3_OR_NEWER
        public static Packet Read(string json) => JsonUtility.FromJson<Packet>(json);
        public string Write() => JsonUtility.ToJson(this);
#else
        static readonly JsonSerializerOptions Options = new JsonSerializerOptions { IncludeFields = true };
        public static Packet Read(string json) => JsonSerializer.Deserialize<Packet>(json, Options);
        public string Write() => JsonSerializer.Serialize(this, Options);
#endif
    }

    // 9주차와 같은 4바이트 길이 헤더를 사용한다. 화면 갱신은 Unity 메인 스레드에서 처리한다.
    public sealed class ArenaConnection : IDisposable
    {
        readonly ConcurrentQueue<string> messages = new ConcurrentQueue<string>();
        readonly SemaphoreSlim writer = new SemaphoreSlim(1);
        readonly TcpClient tcp = new TcpClient();
        readonly UdpClient udp = new UdpClient();
        NetworkStream stream;
        string snapshot;
        string failure;
        volatile bool closed;
        public async Task Join(string host, int tcpPort, int udpPort, string name,
            EntryMode mode = EntryMode.Guest, string loginId = "", string password = "")
        {
            try
            {
                if (mode != EntryMode.Guest)
                {
                    host = "127.0.0.1";
                    if (string.IsNullOrWhiteSpace(loginId) || string.IsNullOrEmpty(password))
                        throw new IOException("아이디와 비밀번호를 입력하세요.");
                }
                var connect = tcp.ConnectAsync(host, tcpPort);
                if (await Task.WhenAny(connect, Task.Delay(5000)) != connect)
                    throw new IOException("접속 시간이 초과됐습니다.");
                await connect;
                if (closed)
                    return;
                tcp.NoDelay = true;
                stream = tcp.GetStream();
                udp.Connect(host, udpPort);
                _ = ReadTcp();
                _ = ReadUdp();
                var request = new Packet { Type = "join", Name = name };
                if (mode != EntryMode.Guest)
                {
                    request.LoginId = loginId.Trim();
                    request.Password = password;
                    request.Register = mode == EntryMode.Register;
                }
                await Send(request);
            }
            catch (Exception ex)
            {
                Fail(ex.Message);
            }
        }

        public async Task Send(Packet packet)
        {
            byte[] body = Encoding.UTF8.GetBytes(packet.Write());
            byte[] full = new byte[4 + body.Length];
            Buffer.BlockCopy(BitConverter.GetBytes(body.Length), 0, full, 0, 4);
            Buffer.BlockCopy(body, 0, full, 4, body.Length);
            await writer.WaitAsync();
            try
            {
                if (!closed)
                    await stream.WriteAsync(full, 0, full.Length);
            }
            catch (Exception ex)
            {
                Fail(ex.Message);
            }
            finally
            {
                writer.Release();
            }
        }

        public void SendInput(Packet input)
        {
            if (closed)
                return;
            byte[] data = Encoding.UTF8.GetBytes(input.Write());
            try
            {
                udp.Send(data, data.Length);
            }
            catch (Exception ex)
            {
                Fail(ex.Message);
            }
        }

        async Task ReadTcp()
        {
            try
            {
                var header = new byte[4];
                while (!closed)
                {
                    await ReadExact(header);
                    int length = BitConverter.ToInt32(header, 0);
                    if (length <= 0 || length > 65535)
                        throw new IOException("패킷 길이 오류");
                    var body = new byte[length];
                    await ReadExact(body);
                    messages.Enqueue(Encoding.UTF8.GetString(body));
                }
            }
            catch (Exception ex)
            {
                Fail(ex.Message);
            }
        }

        async Task ReadExact(byte[] buffer)
        {
            int offset = 0;
            while (offset < buffer.Length)
            {
                int read = await stream.ReadAsync(buffer, offset, buffer.Length - offset).ConfigureAwait(false);
                if (read == 0)
                    throw new IOException("서버와의 연결이 종료됐습니다.");
                offset += read;
            }
        }

        async Task ReadUdp()
        {
            try
            {
                while (!closed)
                {
                    var packet = await udp.ReceiveAsync().ConfigureAwait(false);
                    Interlocked.Exchange(ref snapshot, Encoding.UTF8.GetString(packet.Buffer));
                }
            }
            catch (Exception ex)
            {
                Fail(ex.Message);
            }
        }

        void Fail(string message)
        {
            if (!closed)
                Interlocked.CompareExchange(ref failure, message, null);
        }

        public bool TryRead(out string json) => messages.TryDequeue(out json);
        public string TakeSnapshot() => Interlocked.Exchange(ref snapshot, null);
        public string TakeFailure() => Interlocked.Exchange(ref failure, null);
        public void Dispose()
        {
            closed = true;
            tcp.Close();
            udp.Close();
        }
    }
}
