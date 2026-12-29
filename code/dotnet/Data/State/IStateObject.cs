namespace AvoidClaws.Data.State;

public interface IStateObject
{
    /// <summary>
    ///     Get this objects current <see cref="ObjectState"/>. Passing in the current network tick.
    /// </summary>
    public ObjectState GetCurrentState(uint currentTick);
    /// <summary>
    ///     Set this objects current state to the given <see cref="ObjectState"/>.
    /// </summary>
    public void SetCurrentState(in ObjectState state);
    /// <summary>
    ///     Apply the provided <see cref="ObjectState"/> to object's state history.
    /// </summary>
    public void IngestNetworkState(in ObjectState state);
    /// <summary>
    ///     Get the historically recorded <see cref="ObjectState"/> this object had at the given network tick.
    ///     Null if that slot was never recorded. May be from an older tick, check its NetworkTick.
    /// </summary>
    public ObjectState? GetHistoricState(uint targetTick);
    
    /// <summary>
    ///     INTERNAL SYSTEMS USE ONLY!
    ///     Apply the historical <see cref="ObjectState"/> recorded at the provided tick to the current object.
    /// </summary>
    internal void RewindToTick(uint targetTick);
}