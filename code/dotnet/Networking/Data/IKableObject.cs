#region

using AvoidClaws.World;

#endregion

namespace AvoidClaws.Networking.Data;

public interface IKableObject
{
    /// <summary> The unique network ID assigned to this specific object by the networking system. </summary>
    KableId KableId { get; }

    /// <summary> The network tick this object was officially spawned on </summary>
    uint SpawnedOnTick { get; }

    /// <summary> Tells this object it's KableId. For MapObjects this is procedurally generated. See <see cref="GameWorld.DeriveKableId" /> </summary>
    void SetKableId(KableId kableId);
}