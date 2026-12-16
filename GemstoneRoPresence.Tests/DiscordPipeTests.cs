using System.IO.Pipes;
using Xunit;

namespace GemstoneRoPresence.Tests;

public class DiscordPipeTests
{
    [Fact]
    public async Task CancelledPipeReadReturnsInsteadOfHanging()
    {
        var name = "gemstone-ro-test-" + Guid.NewGuid().ToString("N");
        await using var server = new NamedPipeServerStream(
            name,
            PipeDirection.InOut,
            1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous);
        await using var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
        var accept = server.WaitForConnectionAsync();
        await client.ConnectAsync(2000);
        await accept;

        using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        var started = Environment.TickCount64;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.ReadAsync(new byte[8], timeout.Token).AsTask());
        var elapsed = Environment.TickCount64 - started;

        Assert.True(elapsed < 2000, $"Read blocked for {elapsed}ms.");
    }
}
