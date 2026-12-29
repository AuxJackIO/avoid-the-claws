using AvoidClaws.World;

namespace AvoidClaws.Networking.Data;

public interface IKableObject
{
    /// <summary>
    ///     The unique network ID assigned to this specific object by the networking system.
    /// </summary>
    public KableId KableId { get; }

    /// <summary>
    ///     The network tick this object was officially spawned on
    /// </summary>
    public uint SpawnedOnTick { get; }

    /// <summary>
    ///     Tells this object it's KableId. For MapObjects this is procedurally generated. See <see cref="GameWorld.DeriveKableId"/>
    /// </summary>
    public void SetKableId(KableId kableId);
}