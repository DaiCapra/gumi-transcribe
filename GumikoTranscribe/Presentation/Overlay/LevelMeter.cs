using CommunityToolkit.Mvvm.ComponentModel;

namespace GumikoTranscribe.Presentation.Overlay;

/// <summary>
/// A row of bars, tallest in the middle, that grows and shrinks with the voice, each sound spreading from the
/// middle outward. Levels come in from any thread; the bars move on each <see cref="Tick"/>.
/// </summary>
public sealed class LevelMeter
{
    /// <summary>
    /// Levels at or under this many decibels draw an empty bar, and <see cref="CeilingDecibels"/> a full one.
    /// A quiet room sits under the floor; normal speech fills about three quarters. Low enough for Bluetooth
    /// headsets, whose microphones send speech at only about -50 to -45 dB.
    /// </summary>
    private const double FloorDecibels = -58;

    private const double CeilingDecibels = -14;

    /// <summary>Share of the gap to a louder level closed each tick: rises quickly when speaking starts.</summary>
    private const double Attack = 0.45;

    /// <summary>Share of the gap to a quieter level closed each tick: falls slowly, so pauses between words don't flicker.</summary>
    private const double Release = 0.12;

    /// <summary>Ticks a level takes to move one bar out from the middle, so each sound ripples outward.</summary>
    private const int RippleLag = 2;

    /// <summary>The most each bar dips below its level as it wobbles on its own, so the row looks alive, not stamped.</summary>
    private const double Wobble = 0.3;

    /// <summary>Each bar's height at full level, a soft hill so the row reads as one shape.</summary>
    private static readonly double[] _profile = [0.4, 0.55, 0.72, 0.88, 1, 0.88, 0.72, 0.55, 0.4];

    private static readonly int Middle = _profile.Length / 2;

    // Recent smoothed levels, newest first: the middle bar draws the newest, the outer ones older.
    private readonly double[] _history = new double[Middle * RippleLag + 1];

    private readonly object _levelLock = new();
    private double _levelSum;
    private int _levelCount;

    // The smoothed level, 0 to 1, that the bars are drawn from. UI thread only.
    private double _envelope;

    // Ticks since the clip started, for the wobble. UI thread only.
    private long _time;

    /// <summary>Left to right. Each bar's <see cref="LevelBar.Value"/> is 0 to 1.</summary>
    public IReadOnlyList<LevelBar> Bars { get; } = _profile.Select(_ => new LevelBar()).ToArray();

    /// <summary>Takes a level from any thread; the average since the last <see cref="Tick"/> is drawn.</summary>
    public void Add(float level)
    {
        lock (_levelLock)
        {
            _levelSum += level;
            _levelCount++;
        }
    }

    /// <summary>Moves the bars toward the latest level, smoothed. Call on the UI thread about every 30 ms.</summary>
    public void Tick()
    {
        var target = Scale((float)TakeLevel());
        _envelope += (target - _envelope) * (target > _envelope ? Attack : Release);

        Array.Copy(_history, 0, _history, 1, _history.Length - 1);
        _history[0] = _envelope;
        _time++;

        for (var i = 0; i < Bars.Count; i++)
        {
            var distance = Math.Abs(i - Middle);
            Bars[i].Value = _history[distance * RippleLag] * _profile[i] * (1 - Wobble * Wave(i));
        }
    }

    /// <summary>Empties the bars and drops the levels so far, for a new clip.</summary>
    public void Reset()
    {
        foreach (var bar in Bars)
        {
            bar.Value = 0;
        }

        _envelope = 0;
        _time = 0;
        Array.Clear(_history);
        TakeLevel();
    }

    /// <summary>Loudness on a decibel scale, so quiet speech still moves the bars.</summary>
    public static double Scale(float level)
    {
        if (level <= 0)
        {
            return 0;
        }

        var decibels = 20 * Math.Log10(level);

        return Math.Clamp((decibels - FloorDecibels) / (CeilingDecibels - FloorDecibels), 0, 1);
    }

    // 0 to 1, a different speed and start for each bar, so neighbours don't move together.
    private double Wave(int bar)
    {
        var speed = 0.17 + 0.11 * ((bar * 5) % _profile.Length) / _profile.Length;

        return 0.5 + 0.5 * Math.Sin(_time * speed + bar * 2.3);
    }

    // The average level since the last call, which starts a new average.
    private double TakeLevel()
    {
        lock (_levelLock)
        {
            var level = _levelCount == 0 ? 0 : _levelSum / _levelCount;
            _levelSum = 0;
            _levelCount = 0;

            return level;
        }
    }
}

public sealed partial class LevelBar : ObservableObject
{
    [ObservableProperty]
    public partial double Value { get; set; }
}
