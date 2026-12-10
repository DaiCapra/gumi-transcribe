namespace GumikoTranscribe.Data;

/// <summary>
/// Turns benchmark numbers into the 0 to 100 bars the Models tab shows, with Handy's formulas.
/// Both curves flatten out, so big differences between weak models stay visible while
/// small differences between strong ones do not dominate.
/// </summary>
public static class ModelScores
{
    /// <summary>Real-time factor at which speed scores about 63.</summary>
    public const double SpeedScale = 8;

    /// <summary>Word error rate, in percent, at which accuracy scores about 37.</summary>
    public const double AccuracyScale = 15;

    public static int Speed(double realTimeFactor) =>
        (int)Math.Round(100 * (1 - Math.Exp(-Math.Max(0, realTimeFactor) / SpeedScale)));

    public static int Accuracy(double wordErrorRate) =>
        (int)Math.Round(100 * Math.Exp(-Math.Max(0, wordErrorRate) / AccuracyScale));
}
