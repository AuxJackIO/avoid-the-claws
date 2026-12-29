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

public partial class ActorManager : Node, IService
{
    [Inject]
    protected CoreGame Core { get; } = null!;

    [Export]
    private Node _actorsRoot = null!;

    private readonly Dictionary<KableId, IActor> _spawnedActors = new();
    private ReadOnlyCollection<IActor>? _spawnedActorsSnapshot;
    public ReadOnlyCollection<IActor> SpawnedActors => _spawnedActorsSnapshot ??= _spawnedActors.Values.ToList().AsReadOnly();

    private readonly ActorSpawnedEvent _actorSpawnedEventReusable = new();

    internal void HandleIncomingActor(IActor actor)
    {
        if(actor is not Node nodeObject)
            throw new ArgumentException("Actor is not of type 'Node'");
        
        nodeObject.Reparent(_actorsRoot);
        _spawnedActors.TryAdd(actor.KableId, actor);
        _spawnedActorsSnapshot = null;
        _actorSpawnedEventReusable.Actor = actor;
        Core.EventBus.Publish(_actorSpawnedEventReusable);
    }

    internal void HandleOutgoingActor(IActor actor, uint tick)
    {
        _spawnedActors.Remove(actor.KableId);
        _spawnedActorsSnapshot = null;
    }

    public IActor? GetById(KableId kableId)
    {
        return _spawnedActors.GetValueOrDefault(kableId);
    }
    public IActor? GetById(uint rawKableId)
    {
        return GetById(new KableId(rawKableId));
    }

    public bool CheckExists(KableId kableId)
    {
        return _spawnedActors.ContainsKey(kableId);
    }

    public bool CheckExists(uint rawKableId)
    {
        return CheckExists(new KableId(rawKableId));
    }
}