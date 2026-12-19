namespace AvoidClaws.Stats;

/// <summary>
///     How a stat's current value reacts when its max changes
/// </summary>
public enum StatMaxChangeMode
{
    /// <summary>Current only changes when it ends up above the new max</summary>
    Clamp,

    /// <summary>Current scales with the max, keeping the same percentage</summary>
    KeepRatio
}
