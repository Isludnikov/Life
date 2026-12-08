namespace Life.Core;

public static class Config
{
    public const int XDimension = 33;
    public const int YDimension = 33;
    public const int TimerInterval = 500;
    public const int HistoryLimit = 1000;

    /// <summary>Version of the saved-state format; files with another version are rejected.</summary>
    public const string Version = "0.1";
}
