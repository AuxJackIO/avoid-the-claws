#region

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using AvoidClaws.Actors;
using AvoidClaws.Events.Lifecycle;
using AvoidClaws.Networking.Data;
using AvoidClaws.Services;
using Godot;

#endregion

namespace AvoidClaws.World.Managers;

public partial class ActorManager
    : Node,
      IService
{
    [Inject]
    protected CoreGame Core { get; } = null!;

    [Export]
    private Node _actorsRoot = null!;

    private readonly Dictionary<KableId, IActor>          _spawnedActors         = new Dictionary<KableId, IActor>();
    private readonly Dictionary<PhysicsBody3D, GameActor> _actorsWithPhysicsBody = new Dictionary<PhysicsBody3D, GameActor>();
    private          ReadOnlyCollection<IActor>?          _spawnedActorsSnapshot;
    public           ReadOnlyCollection<IActor>           SpawnedActors => _spawnedActorsSnapshot ??= _spawnedActors.Values.ToList().AsReadOnly();

    private readonly ActorSpawnedEvent _actorSpawnedEventReusable = new ActorSpawnedEvent();

    internal void HandleIncomingActor(IActor actor)
    {
        if (actor is not Node nodeObject)
            throw new ArgumentException("Actor is not of type 'Node'");

        nodeObject.Reparent(_actorsRoot);
        _spawnedActors.TryAdd(actor.KableId, actor);
        _spawnedActorsSnapshot = null;

        // If the IActor is a GameActor, and has a non-null PhysicsBody property
        if (actor is GameActor { PhysicsBody: not null } gameActor)
            _actorsWithPhysicsBody[gameActor.PhysicsBody] = gameActor;

        _actorSpawnedEventReusable.Actor = actor;
        Core.EventBus.Publish(_actorSpawnedEventReusable);
    }

    internal void HandleOutgoingActor(IActor actor, uint tick)
    {
        _spawnedActors.Remove(actor.KableId);
        _spawnedActorsSnapshot = null;

        // If the IActor is a GameActor, and has a non-null PhysicsBody property
        if (actor is GameActor { PhysicsBody: not null } gameActor)
            _actorsWithPhysicsBody.Remove(gameActor.PhysicsBody);
    }

    public IActor? GetActorById(KableId kableId) => _spawnedActors.GetValueOrDefault(kableId);

    public IActor? GetActorById(uint rawKableId) => GetActorById(new KableId(rawKableId));

    public bool CheckActorExists(KableId kableId) => _spawnedActors.ContainsKey(kableId);

    public bool CheckActorExists(uint rawKableId) => CheckActorExists(new KableId(rawKableId));

    public GameActor? GetActorByPhysicsBody(PhysicsBody3D physicsBody) => _actorsWithPhysicsBody.GetValueOrDefault(physicsBody);
}