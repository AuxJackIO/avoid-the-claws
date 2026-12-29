namespace AvoidClaws.Glue.interfaces;

public interface ILifecycleObject
{
    /// <summary>
    ///    Should be true after <see cref="Start"/> is called, and remain true until <see cref="Stop"/> is called.
    /// </summary>
    public bool CoreProcessingEnabled { get; }
    /// <summary>
    ///     Object is spawned but not in scene tree yet. Do not begin processing or accessing anything external.
    /// </summary>
    public void Spawned(uint spawnedTick);
    
    /// <summary>
    ///     Object is now properly registered into the game world. Access to non-service objects is now safe.
    /// </summary>
    public void Start(uint tick);

    /// <summary>
    ///     Object is being told to stop all processing(to pause, essentially)
    /// </summary>
    public void Stop(uint tick);

    /// <summary>
    ///     Object is being told it is about to be unregistered from the game world and destroyed
    /// </summary>
    public void Teardown(uint tick);
}