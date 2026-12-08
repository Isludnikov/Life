namespace Life.Core;

public enum StepResult
{
    /// <summary>The field changed into a state not seen recently.</summary>
    Normal,

    /// <summary>No live cells were left, so no step was made.</summary>
    Dead,

    /// <summary>The new state repeats one from the history.</summary>
    Cycling,
}
