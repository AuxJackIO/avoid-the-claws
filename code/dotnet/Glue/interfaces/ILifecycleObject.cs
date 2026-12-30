namespace AvoidClaws.Glue.interfaces;

public interface ILifecycleObject
{
    /// <summary> Should be true after <see cref="Start" /> is called, and remain true until <see cref="Stop" /> is called. </summary>
    bool CoreProcessingEnabled { get; }

    /// <summary> Object is officially 'spawned' and is in the scene tree. All non-nullable properties must be valid after this call concludes. </summary>
    void Spawned(uint spawnedTick);

    /// <summary> Object is being told to begin normal processing functionality, or to resume processing if <see cref="Stop" /> was previously called. </summary>
    void Start(uint tick);

    /// <summary> Object is being told to stop all processing(to pause, essentially) </summary>
    void Stop(uint tick);

    /// <summary> Object is being told it is about to be unregistered from the game world and destroyed </summary>
    void Teardown(uint tick);
}