namespace Life.Core;

public static class Config
{
    public const int XDimension = 33;
    public const int YDimension = 33;
    public const bool DefaultToroidal = true;
    public const int TimerInterval = 500;
    public const int HistoryLimit = 100;

    /// <summary>Smallest side the UI offers; the model itself accepts 1.</summary>
    public const int MinDimension = 3;

    /// <summary>
    /// Largest side of a field. The history keeps up to <see cref="HistoryLimit"/> copies of the field,
    /// so 200x200 already costs about 40 MB.
    /// </summary>
    public const int MaxDimension = 200;

    /// <summary>Most iterations one "run N" command may compute.</summary>
    public const int MaxRunIterations = 1_000_000;
}
