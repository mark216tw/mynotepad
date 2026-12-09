using MyNotepad.Services;
using Xunit;

namespace MyNotepad.Tests;

public sealed class SingleInstanceServiceTests
{
    [Fact]
    public void ParseArgsExtractsFilesAndLineNumber()
    {
        var req = SingleInstanceService.ParseArgs(["foo.txt", "-n42", "bar.json"]);

        Assert.Equal(2, req.FilePaths.Count);
        Assert.EndsWith("foo.txt", req.FilePaths[0]);
        Assert.EndsWith("bar.json", req.FilePaths[1]);
        Assert.Equal(42, req.GoToLine);
    }

    [Fact]
    public async Task PrimaryReceivesLaunchRequestFromSecondaryOverNamedPipe()
    {
        var key = $"MyNotepad_Test_{Guid.NewGuid():N}";
        using var primary = new SingleInstanceService(key);
        Assert.True(primary.TryAcquirePrimary());

        var tcs = new TaskCompletionSource<LaunchRequest>(TaskCreationOptions.RunContinuationsAsynchronously);
        primary.LaunchRequestReceived += req => tcs.TrySetResult(req);
        primary.StartListening();

        using var secondary = new SingleInstanceService(key);
        Assert.False(secondary.TryAcquirePrimary());
        Assert.True(secondary.SendArgsToPrimary(["sample.txt", "-n15"]));

        var received = await tcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Single(received.FilePaths);
        Assert.EndsWith("sample.txt", received.FilePaths[0]);
        Assert.Equal(15, received.GoToLine);
    }
}
