using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Data;

public class PriorityGateTests
{
    private readonly PriorityGate _gate = new();

    [Fact]
    public async Task Lets_One_In()
    {
        await _gate.WaitAsync();

        Assert.False(_gate.WaitAsync().IsCompleted);
    }

    [Fact]
    public async Task Foreground_Goes_First()
    {
        await _gate.WaitAsync();
        var background = _gate.WaitAsync(background: true);
        var foreground = _gate.WaitAsync();

        _gate.Release();
        await foreground;

        Assert.False(background.IsCompleted);
    }

    [Fact]
    public async Task Background_Gets_Its_Turn()
    {
        await _gate.WaitAsync();
        var background = _gate.WaitAsync(background: true);

        _gate.Release();

        await background;
    }

    [Fact]
    public async Task Skips_Cancelled_Waiter()
    {
        using var cancel = new CancellationTokenSource();
        await _gate.WaitAsync();
        var cancelled = _gate.WaitAsync(cancellationToken: cancel.Token);
        var next = _gate.WaitAsync(background: true);

        cancel.Cancel();
        _gate.Release();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled);
        await next;
    }
}
