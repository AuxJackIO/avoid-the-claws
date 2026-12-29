namespace AvoidClaws.Events;

/// <summary>
///     Represents a common global event that can be listened to by any GameObject.cs.
///     Instances are reused: don't keep one after your handler returns, nor publish the same event type from inside its handler.
/// </summary>
public abstract record GameEvent
{
    private bool _cancelled;

    public bool GetCancelled()
    {
        return _cancelled;
    }

    public void SetCancelled()
    {
        _cancelled = true;
    }

    /// <summary>
    ///     Called before every publish, so a reused event doesn't start out cancelled
    /// </summary>
    internal void ResetCancelled()
    {
        _cancelled = false;
    }
}