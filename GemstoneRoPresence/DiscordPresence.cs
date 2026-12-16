using System.Buffers.Binary;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace GemstoneRoPresence;

public sealed class DiscordPresence : IDisposable
{
    public const string ClientId = "1582781608141000745";

    const int OpcodeHandshake = 0;
    const int OpcodeFrame = 1;
    const int OpcodeClose = 2;
    const int OpcodePing = 3;
    const int OpcodePong = 4;

    readonly string _activityName;
    NamedPipeClientStream? _pipe;

    public DiscordPresence(string activityName)
    {
        _activityName = string.IsNullOrWhiteSpace(activityName) ? GameVersion.Title : activityName.Trim();
    }

    public bool TrySet(CharacterSnapshot snapshot)
    {
        try
        {
            EnsureConnected();
            var payload = JsonSerializer.Serialize(new
            {
                cmd = "SET_ACTIVITY",
                args = new
                {
                    pid = Environment.ProcessId,
                    activity = new
                    {
                        type = 0,
                        name = TrimField(_activityName),
                        details = TrimField(snapshot.Details),
                        state = TrimField(snapshot.State),
                        buttons = new[]
                        {
                            new { label = "Play Gemstone", url = "https://gemstonero.com/i/GREY7288" },
                        },
                    },
                },
                nonce = Guid.NewGuid().ToString("N"),
            });
            WriteFrame(_pipe!, OpcodeFrame, payload);
            var response = ReadCommandFrame(_pipe!);
            if (IsError(response))
            {
                throw new IOException("Discord rejected the presence update.");
            }

            return true;
        }
        catch (Exception)
        {
            Disconnect();
            return false;
        }
    }

    public void Dispose()
    {
        Disconnect();
    }

    void EnsureConnected()
    {
        if (_pipe is { IsConnected: true })
        {
            return;
        }

        Disconnect();
        for (var index = 0; index <= 9; index++)
        {
            var pipe = new NamedPipeClientStream(
                ".",
                $"discord-ipc-{index}",
                PipeDirection.InOut,
                PipeOptions.Asynchronous);
            try
            {
                pipe.Connect(200);
                WriteFrame(pipe, OpcodeHandshake, JsonSerializer.Serialize(new { v = 1, client_id = ClientId }));
                var response = ReadCommandFrame(pipe);
                if (response.Opcode != OpcodeFrame)
                {
                    throw new IOException("Discord handshake was rejected.");
                }

                _pipe = pipe;
                return;
            }
            catch (Exception)
            {
                pipe.Dispose();
            }
        }

        throw new IOException("Discord IPC pipe was not found.");
    }

    void Disconnect()
    {
        if (_pipe is null)
        {
            return;
        }

        try
        {
            _pipe.Dispose();
        }
        catch (Exception)
        {
            // The pipe is already unusable.
        }

        _pipe = null;
    }

    static string TrimField(string value) => value.Length <= 128 ? value : value[..128];

    static bool IsError(PipeFrame frame)
    {
        try
        {
            using var document = JsonDocument.Parse(frame.Payload);
            return document.RootElement.TryGetProperty("evt", out var evt)
                && string.Equals(evt.GetString(), "ERROR", StringComparison.OrdinalIgnoreCase);
        }
        catch (JsonException)
        {
            return true;
        }
    }

    static void WriteFrame(Stream pipe, int opcode, string json)
    {
        var payload = Encoding.UTF8.GetBytes(json);
        var frame = new byte[8 + payload.Length];
        BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(0, 4), opcode);
        BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(4, 4), payload.Length);
        payload.CopyTo(frame.AsSpan(8));
        using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(1500));
        pipe.WriteAsync(frame, timeout.Token).AsTask().GetAwaiter().GetResult();
    }

    static PipeFrame ReadCommandFrame(Stream pipe)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var frame = ReadFrame(pipe);
            if (frame.Opcode == OpcodePing)
            {
                WriteFrame(pipe, OpcodePong, frame.Payload);
                continue;
            }

            if (frame.Opcode == OpcodeClose)
            {
                throw new IOException("Discord closed the pipe.");
            }

            return frame;
        }

        throw new IOException("Discord sent too many pipe frames.");
    }

    static PipeFrame ReadFrame(Stream pipe)
    {
        var header = ReadExact(pipe, 8);
        var opcode = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(0, 4));
        var length = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4, 4));
        if (length < 0 || length > 65536)
        {
            throw new IOException("Discord sent a frame with an invalid length.");
        }

        var payload = length == 0
            ? ""
            : Encoding.UTF8.GetString(ReadExact(pipe, length));
        return new PipeFrame(opcode, payload);
    }

    static byte[] ReadExact(Stream pipe, int length)
    {
        var buffer = new byte[length];
        var read = 0;
        while (read < length)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(1500));
            int count;
            try
            {
                count = pipe.ReadAsync(buffer.AsMemory(read, length - read), timeout.Token)
                    .AsTask()
                    .GetAwaiter()
                    .GetResult();
            }
            catch (OperationCanceledException)
            {
                throw new IOException("Discord did not respond in time.");
            }

            if (count == 0)
            {
                throw new IOException("Discord closed the pipe.");
            }

            read += count;
        }

        return buffer;
    }

    readonly record struct PipeFrame(int Opcode, string Payload);
}
