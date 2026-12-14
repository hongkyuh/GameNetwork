using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text.Json;

namespace AnimalFighter;

// 9주차 실습과 같은 4바이트 길이 + UTF-8 JSON 형식이다.
internal static class PacketHelper
{
    internal static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    public static byte[] Frame(object message)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(message, Json);
        var frame = new byte[4 + body.Length];
        BinaryPrimitives.WriteInt32LittleEndian(frame, body.Length);
        body.CopyTo(frame, 4);
        return frame;
    }

    public static async Task<Wire?> ReceiveAsync(NetworkStream stream, CancellationToken ct)
    {
        var header = new byte[4];
        if (!await ReceiveExactAsync(stream, header, ct)) return null;
        int length = BinaryPrimitives.ReadInt32LittleEndian(header);
        if (length is < 1 or > 65535) throw new InvalidDataException("패킷 길이가 범위를 벗어났습니다.");

        var body = new byte[length];
        if (!await ReceiveExactAsync(stream, body, ct)) return null;
        return JsonSerializer.Deserialize<Wire>(body, Json);
    }

    private static async Task<bool> ReceiveExactAsync(NetworkStream stream, Memory<byte> buffer, CancellationToken ct)
    {
        while (!buffer.IsEmpty)
        {
            int count = await stream.ReadAsync(buffer, ct);
            if (count == 0) return false;
            buffer = buffer[count..];
        }
        return true;
    }
}
