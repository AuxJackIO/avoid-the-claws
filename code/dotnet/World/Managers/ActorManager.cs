#region

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using AvoidClaws.code.dotnet.Actors;
using AvoidClaws.code.dotnet.Events.Lifecycle;
using AvoidClaws.code.dotnet.Networking.Data;
using AvoidClaws.code.dotnet.Services;
using AvoidClaws.code.dotnet.Util.Exceptions;
using Godot;

#endregion

namespace AvoidClaws.code.dotnet.World.Managers;

public partial class ActorManager : Node, IService
{
    [Inject]
    protected CoreGame Core { get; } = null!;

    [Export]
    private Node _actorsRoot = null!;

    private readonly Dictionary<KableId, IActor> _spawnedActors = new();
    public ReadOnlyCollection<IActor> SpawnedActors => _spawnedActors.Values.ToList().AsReadOnly();

    private readonly ActorSpawnedEvent _actorSpawnedEventReusable = new();

    internal void HandleIncomingActor(IActor actor)
    {
        if(actor is not Node nodeObject)
            throw new ArgumentException("Actor is not of type 'Node'");
        
        _actorsRoot.AddChild(nodeObject);
        _spawnedActors.TryAdd(actor.KableId, actor);
        _actorSpawnedEventReusable.Actor = actor;
        Core.EventBus.Publish(_actorSpawnedEventReusable);
    }

    internal void HandleOutgoingActor(IActor actor, uint tick)
    {
        _spawnedActors.Remove(actor.KableId);
    }

    public IActor? GetById(KableId kableId)
    {
        return (IActor?)_spawnedActors.FirstOrDefault(x => x.Key == kableId).Value;
    }
    public IActor? GetById(uint rawKableId)
    {
        return (IActor?)_spawnedActors.FirstOrDefault(x => x.Key.Id == rawKableId).Value;
    }

    public bool CheckExists(KableId kableId)
    {
        return CheckExists(kableId.Id);
    }

    public bool CheckExists(uint rawKableId)
    {
        return _spawnedActors.Any(x => x.Key.Id == rawKableId);
    }
}