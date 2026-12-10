using GumikoTranscribe.Presentation;

namespace GumikoTranscribe.Tests.Presentation;

public class CoalescerTests
{
    private TaskCompletionSource _job = new();
    private int _runs;

    [Fact]
    public void Runs_At_Once()
    {
        _ = Coalescer().RunAsync();

        Assert.Equal(1, _runs);
    }

    [Fact]
    public async Task Folds_Burst_Into_One()
    {
        var coalescer = Coalescer();
        var first = coalescer.RunAsync();
        _ = coalescer.RunAsync();
        _ = coalescer.RunAsync();

        var job = _job;
        _job = new TaskCompletionSource();
        _job.SetResult();
        job.SetResult();
        await first;

        Assert.Equal(2, _runs);
    }

    private Coalescer Coalescer() => new(() =>
    {
        _runs++;
        return _job.Task;
    });
}
