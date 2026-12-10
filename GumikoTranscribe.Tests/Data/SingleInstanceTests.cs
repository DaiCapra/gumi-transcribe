using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Data;

public class SingleInstanceTests
{
    // Its own name for each test, so they never meet the running app or each other.
    private readonly string _name = "GumikoTranscribe-Test-" + Guid.NewGuid();

    [Fact]
    public void First_Copy_Runs()
    {
        using var first = SingleInstance.Claim(_name);

        Assert.NotNull(first);
    }

    [Fact]
    public void Second_Copy_Exits()
    {
        using var first = SingleInstance.Claim(_name);

        Assert.Null(ClaimElsewhere());
    }

    [Fact]
    public void Runs_After_First_Closes()
    {
        SingleInstance.Claim(_name)!.Dispose();

        using var second = ClaimElsewhere();

        Assert.NotNull(second);
    }

    [Fact]
    public void Disposes_Twice()
    {
        var first = SingleInstance.Claim(_name)!;

        first.Dispose();
        first.Dispose();

        using var second = ClaimElsewhere();
        Assert.NotNull(second);
    }

    [Fact]
    public void Second_Copy_Wakes_First()
    {
        using var first = SingleInstance.Claim(_name)!;
        using var woken = new ManualResetEventSlim();
        first.OnWake(woken.Set);

        ClaimElsewhere();

        Assert.True(woken.Wait(TimeSpan.FromSeconds(5)));
    }

    // On another thread, as another copy of the app would be: the thread holding a claim may always take it again.
    private SingleInstance? ClaimElsewhere()
    {
        SingleInstance? claim = null;
        var thread = new Thread(() => claim = SingleInstance.Claim(_name));
        thread.Start();
        thread.Join();

        return claim;
    }
}
