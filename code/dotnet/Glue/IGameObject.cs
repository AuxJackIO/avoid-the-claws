#region

using AvoidClaws.Actors;
using AvoidClaws.Data.State;
using AvoidClaws.Glue.interfaces;
using AvoidClaws.Networking.Data;

#endregion

namespace AvoidClaws.Glue;

/// <summary>
///     Interface methods for all spawnable objects in the scene(Actors, Controllers, etc.)
/// </summary>
public interface IGameObject : IKableObject, IStateObject, ILifecycleObject
{
    /// <summary>
    ///     The KableConnectionId 'officially' is the only one permitted to provide inputs to this object. See <see cref="GameActor.IsLogicAuthority"/>
    /// </summary>
    KableConnection AuthorityConnection { get; }

    /// <summary>
    ///     True if spawned during runtime. False if this object is a 'MapObject' I.E. pre-placed in the map prefab file itself.
    /// </summary>
    bool IsRuntimeSpawned { get; set; }

    /// <summary>
    ///     Called every game tick by the world management systems
    /// </summary>
    void HandleNetTick(uint tick);

    /// <summary>
    ///     Sets the <see cref="AuthorityConnection"/> of this object.
    /// </summary>
    internal void SetAuthorityConnection(KableConnection connectionId);
}