#region

using System;
using System.Collections.Generic;
using System.Linq;
using AvoidClaws.Actors;
using AvoidClaws.Buffs;
using AvoidClaws.Controllers;
using AvoidClaws.Events.Lifecycle;
using AvoidClaws.Extensions;
using AvoidClaws.Glue;
using AvoidClaws.Glue.Managers;
using AvoidClaws.Networking.Data;
using AvoidClaws.Networking.Packets.Objects;
using AvoidClaws.Services;
using AvoidClaws.Util;
using AvoidClaws.Util.Exceptions;
using AvoidClaws.World.Managers;
using Godot;
using Microsoft.Extensions.Logging;

#endregion

namespace AvoidClaws.World;

public partial class GameWorld : Node, IService
{
    [Export]
    public Camera3D? DefaultSpectatorCamera { get; private set; }

    [Export]
    public ActorManager Actors { get; private set; } = null!;

    [Export]
    public ControllerManager Controllers { get; private set; } = null!;

    [Export]
    public BuffManager Buffs { get; private set; } = null!;

    [Export]
    public Node3D LevelRoot { get; private set; } = null!;

    [Inject]
    protected CoreGame Core { get; } = null!;

    [Inject]
    private ILogger<GameWorld> Log { get; } = null!;
    
    private uint _latestNetworkTick = 0;
    private bool _lastNetworkTickWasReconciliationMode = false;

    public IEnumerable<IGameObject> GameObjects => Actors.SpawnedActors.Concat<IGameObject>(Controllers.SpawnedControllers).Concat(MapObjects.Values).Distinct();
    public IEnumerable<IGameObject> GameObjectsIncludingQueued => Actors.SpawnedActors.Concat<IGameObject>(Controllers.SpawnedControllers).Concat(MapObjects.Values).Concat(_gameObjectsQueuedToStartNextTick).Distinct();
    public IEnumerable<IActor> ActorsIncludingQueued => Actors.SpawnedActors.Concat(_gameObjectsQueuedToStartNextTick.OfType<IActor>()).Distinct();
    public IEnumerable<IController> ControllersIncludingQueued => Controllers.SpawnedControllers.Concat(_gameObjectsQueuedToStartNextTick.OfType<IController>()).Distinct();

    private readonly DestroyObjectPacket _destroyObjectPacketReusable = new();
    private readonly List<IGameObject> _gameObjectsQueuedToStartNextTick = new();

#region MAP OBJECTS

    /// <summary>The map currently loaded through <see cref="ChangeMapTo" /></summary>
    public PackedScene? CurrentMap { get; private set; }

    private Node? _currentMapRoot;
    private ulong _mapSeed;

    /// <summary>
    ///     IGameObjects that came with the map (placed in the editor), indexed by their KableId.
    ///     Each object's KableId is calculated from the map prefab via it's ResourcePath and scene tree location,
    ///     so the map object KableId's are identical on every server and client running the same map.
    /// </summary>
    private readonly Dictionary<uint, IGameObject> _mapObjects = new();

    public IReadOnlyDictionary<uint, IGameObject> MapObjects => _mapObjects;

    /// <summary>Hash of the map + every map object id it contained when loaded. Equal on peers with the same map.</summary>
    public ulong MapObjectsChecksum { get; private set; }

    /// <summary>Map objects that still exist in-world (not destroyed since the map was loaded)</summary>
    public IEnumerable<uint> AliveMapObjectIds => _mapObjects
        .Where(x => x.Value is not Node node || (IsInstanceValid(node) && !IsBeingDeleted(node)))
        .Select(x => x.Key);

#endregion

    public override void _EnterTree()
    {
        base._EnterTree();

        GetTree().NodeAdded += OnNodeAdded;
        GetTree().NodeRemoved += OnNodeRemoved;
    }

    public override void _ExitTree()
    {
        GetTree().NodeAdded -= OnNodeAdded;
        GetTree().NodeRemoved -= OnNodeRemoved;
    }

    public void ResetWorld()
    {
        List<IGameObject> objectsToDestroy = new();
        objectsToDestroy.AddRange(Actors.SpawnedActors);
        objectsToDestroy.AddRange(Controllers.SpawnedControllers);
        // Applied buffs are freed together with their actor
        objectsToDestroy.AddRange(Buffs.SpawnedBuffs.Where(x => x.ParentActor == null));
        objectsToDestroy.ForEach(x => DestroyObject(x.KableId));
        
        foreach (var child in LevelRoot.GetChildren())
            child.QueueFree();

        CurrentMap = null;
        _currentMapRoot = null;
        _mapObjects.Clear();
        MapObjectsChecksum = 0;
    }

    public void DestroyObject(KableId kableId)
    {
        IGameObject? target = FindGameObjectIncludingQueued(kableId);
        if (target == null)
            return;

        _gameObjectsQueuedToStartNextTick.Remove(target);

        DestroyObject(target);
    }

    /// <summary>
    ///     Like <see cref="GetGameObject(KableId)" />, but also finds objects that only get registered on the next tick,
    ///     and map objects the world managers don't track (e.g. components placed in the map)
    /// </summary>
    public IGameObject? FindGameObjectIncludingQueued(KableId kableId)
    {
        return GetGameObject(kableId)
               ?? _gameObjectsQueuedToStartNextTick.FirstOrDefault(x => x.KableId == kableId)
               ?? _mapObjects.GetValueOrDefault(kableId.Id);
    }

    public void DestroyObject(IGameObject target)
    {
        if (target is IBuff { ParentActor: not null } buff)
        {
            buff.ParentActor.RemoveBuff(buff, _latestNetworkTick);
            return;
        }

        if (Core.Network.IsServer)
        {
            _destroyObjectPacketReusable.TargetObjectId = target.KableId;
            Core.Network.SendToAllReliableOrdered(_destroyObjectPacketReusable);
        }

        target.Stop(_latestNetworkTick);
        target.Teardown(_latestNetworkTick);

        if (target is Node node)
            node.QueueFree();
    }

    public T? GetGameObject<T>(KableId kableId) where T : IGameObject
    {
        var found = default(T);

        found ??= (T?)Actors.GetById(kableId);
        found ??= (T?)Controllers.GetById(kableId);
        found ??= (T?)Buffs.GetById(kableId);

        return found;
    }

    public IGameObject? GetGameObject(KableId kableId)
    {
        return GetGameObject<IGameObject>(kableId);
    }

    /// <summary>
    ///     Also finds actors that were spawned but only get registered on the next tick
    /// </summary>
    public IActor? FindActorIncludingQueued(KableId kableId)
    {
        return Actors.GetById(kableId)
               ?? _gameObjectsQueuedToStartNextTick.OfType<IActor>().FirstOrDefault(x => x.KableId == kableId);
    }

    public bool DoesKableIdExist(KableId kableId)
    {
        return DoesKableIdExist(kableId.Id);
    }
    public bool DoesKableIdExist(uint rawKableId)
    {
        return Actors.CheckExists(rawKableId) || Controllers.CheckExists(rawKableId) || Buffs.CheckExists(rawKableId);
    }




    /// <summary>
    ///     Ids for objects that enter the tree without one. Derived from the nearest ancestor that has an id
    ///     (an IGameObject, or the map root) plus the relative node path, so instantiating the same PackedScene
    ///     yields the same ids on the server and every client. Covers map-placed objects and children of spawned prefabs.
    ///     Objects without such an ancestor (runtime roots on the server) get a random id, which spawn packets replicate.
    /// </summary>
    private KableId DeriveKableId(Node node)
    {
        ulong seed;
        Node? anchor;

        if (node == _currentMapRoot)
        {
            seed = _mapSeed;
            anchor = node;
        }
        else
        {
            anchor = node.GetParent();
            while (anchor != null && anchor != this && anchor != _currentMapRoot && !(anchor is IGameObject { KableId.IsValid: true }))
                anchor = anchor.GetParent();

            if (anchor == null || anchor == this)
                return Core.GenerateUniqueKableId();

            seed = anchor == _currentMapRoot ? _mapSeed : ((IGameObject)anchor).KableId.Id;
        }

        string key = $"{seed}/{anchor.GetPathTo(node)}";
        uint id = (uint)HashHelper.FastHash(key);
        for (var attempt = 1; id == 0 || IsKableIdTaken(id); attempt++)
        {
            Log.LogWarning("Derived KableId collision for '{Key}', rehashing (attempt {Attempt})", key, attempt);
            id = (uint)HashHelper.FastHash($"{key}#{attempt}");
            if (attempt > 4)
            {
                Log.LogCritical("Derived KableId collision for '{Key}', giving up", key);
                throw new ProceduralCollisionException();
            }
        }

        return new KableId(id);
    }

    private bool IsKableIdTaken(uint rawKableId)
    {
        return FindGameObjectIncludingQueued(new KableId(rawKableId)) is { } existing
               && !(existing is Node node && (!IsInstanceValid(node) || IsBeingDeleted(node)));
    }

    /// <summary>The node or one of its ancestors is queued for deletion</summary>
    private static bool IsBeingDeleted(Node node)
    {
        for (Node? current = node; current != null; current = current.GetParent())
        {
            if (current.IsQueuedForDeletion())
                return true;
        }

        return false;
    }


    private void OnNodeAdded(Node node)
    {
        if (node is not IGameObject gameObject)
            return;
        
        if (gameObject.KableId is not { IsValid: true })
        {
            gameObject.KableSetup(DeriveKableId(node));
        }
        
        if(!_gameObjectsQueuedToStartNextTick.Contains(gameObject))
        {
            gameObject.SetKableAuthority(Core.Network.GetServerConnectionId());
            _gameObjectsQueuedToStartNextTick.Add(gameObject);
        }
    }
    private void OnNodeRemoved(Node node)
    {
        if (node is not IGameObject gameObject)
            return;

        // Reparenting also removes from the tree, only drop map objects that are really going away
        if (IsBeingDeleted(node) && _mapObjects.GetValueOrDefault(gameObject.KableId?.Id ?? 0) == gameObject)
            _mapObjects.Remove(gameObject.KableId!.Id);

        if (!gameObject.KableId.IsValid)
            return;
        
        gameObject.Stop(_latestNetworkTick);

        switch (node)
        {
            case IActor actor:
            {
                Actors.HandleOutgoingActor(actor, _latestNetworkTick);
                break;
            }
            case IController controller:
            {
                Controllers.HandleOutgoingController(controller, _latestNetworkTick);
                break;
            }
            case IBuff buff:
            {
                Buffs.HandleOutgoingBuff(buff, _latestNetworkTick);
                break;
            }
        }
        
        Core.EventBus.Publish
        (
            new GameObjectDespawnedEvent
            {
                GameObject = gameObject
            }
        );

        gameObject.Teardown(_latestNetworkTick);
    }


    internal void ProcessNetTick(uint tick, bool isReconciliation = false)
    {
        _latestNetworkTick = tick;

        // Indexed because starting an object can spawn (and so queue) more objects
        for (int i = 0; i < _gameObjectsQueuedToStartNextTick.Count; i++)
        {
            IGameObject gameObject = _gameObjectsQueuedToStartNextTick[i];

            if (gameObject is Node queuedNode && (!IsInstanceValid(queuedNode) || !queuedNode.IsInsideTree() || queuedNode.IsQueuedForDeletion()))
                continue;

            if (!gameObject.IsRuntimeSpawned && gameObject is Node queuedMapNode)
            {
                if (_currentMapRoot != null && (queuedMapNode == _currentMapRoot || _currentMapRoot.IsAncestorOf(queuedMapNode)))
                    _mapObjects[gameObject.KableId.Id] = gameObject;
            }

            gameObject.Spawned(_latestNetworkTick);
        
            switch (gameObject)
            {
                case IActor actor:
                {
                    Actors.HandleIncomingActor(actor);
                    break;
                }
                case IController controller:
                {
                    Controllers.HandleIncomingController(controller);
                    break;
                }
                case IBuff buff:
                {
                    Buffs.HandleIncomingBuff(buff);
                    break;
                }
            }
            
            gameObject.Start(_latestNetworkTick);
        }
        
        _gameObjectsQueuedToStartNextTick.Clear();
        
        foreach (IController controller in Controllers.SpawnedControllers)
        {
            if (isReconciliation)
                controller.HandleReconciliationTick(tick);
            else
                controller.HandleNetTick(tick);
        }

        foreach (IActor actor in Actors.SpawnedActors)
        {
            actor.HandleNetTick(tick);
        }
        
        Core.StepPhysics3D(NetworkManager.TickDeltaTime);

        if (!isReconciliation)
        {
            Core.FlushPhysics3D();
            foreach (IActor actor in Actors.SpawnedActors)
            {
                if (actor is PhysicsBody3D physicsActor3D)
                {
                    physicsActor3D.ForceUpdateTransform();
                }
            }

            foreach (GameActor actor in Actors.SpawnedActors.OfType<GameActor>())
            {
                actor.HandlePhysicsStepped(tick, false);
            }

            if (_lastNetworkTickWasReconciliationMode)
            {
                _lastNetworkTickWasReconciliationMode = false;
                foreach (IActor actor in Actors.SpawnedActors)
                {
                    if (actor is Node3D node)
                    {
                        node.GetGlobalTransformInterpolated();
                        node.ResetPhysicsInterpolation();
                    }
                }
            }
        }
        else
        {
            foreach (GameActor actor in Actors.SpawnedActors.OfType<GameActor>())
            {
                actor.HandlePhysicsStepped(tick, true);
            }

            _lastNetworkTickWasReconciliationMode = true;
        }
    }

    public void ChangeMapTo(PackedScene map)
    {
        ResetWorld();

        var mapNode = map.Instantiate();
        if (mapNode is null)
            return;

        // Set these values before adding to scene tree, the map's objects derive their KableIds from this while entering the tree
        CurrentMap = map;
        _currentMapRoot = mapNode;
        _mapSeed = HashHelper.FastHash(map.ResourcePath);
        _mapObjects.Clear();

        LevelRoot.AddChild(mapNode);

        // Because of the 1-tick deferment of '_gameObjectsQueuedToStartNextTick'
        // we need to manually initialize the '_mapObjects' list immediately.
        foreach (Node node in GetAllDescendantsOf(mapNode))
        {
            if (node is IGameObject { IsRuntimeSpawned: false, KableId.IsValid: true } gameObject && !HasGameObjectAncestorBelow(node, mapNode))
                _mapObjects[gameObject.KableId.Id] = gameObject;
        }

        List<byte> checksumInput = new(System.Text.Encoding.UTF8.GetBytes(map.ResourcePath));
        foreach (uint id in _mapObjects.Keys.Order())
            checksumInput.AddRange(BitConverter.GetBytes(id));
        MapObjectsChecksum = HashHelper.FastHash(checksumInput.ToArray());
    }

    /// <summary>True if an IGameObject sits between node and root (node is owned by it, e.g. an actor's component)</summary>
    private static bool HasGameObjectAncestorBelow(Node node, Node root)
    {
        for (Node? current = node.GetParent(); current != null && current != root; current = current.GetParent())
        {
            if (current is IGameObject)
                return true;
        }

        return false;
    }

    public List<Node> GetAllDescendantsOf(Node rootNode)
    {
        List<Node> currentList = [rootNode];

        foreach (Node child in rootNode.GetChildren())
            currentList.AddRange(GetAllDescendantsOf(child));

        return currentList;
    }

    public IEnumerable<IGameObject> GetAllOwnedBy(KableConnection owner)
    {
        return GameObjectsIncludingQueued.Where(x => x.AuthorityConnectionId == owner.ConnectionId).ToList().AsReadOnly();
    }
    
    
    public IGameObject SpawnPrefab(PackedScene? prefab, KableId? presetKableId = null)
    {
        if (prefab == null || !(prefab.CanInstantiate()))
            throw new InvalidPrefabException();
        
        if (presetKableId?.Id < 1)
            presetKableId = null;

        if (!typeof(IGameObject).IsAssignableFrom(prefab.GetRootNodeType()))
        {
            throw new InvalidPrefabException("Given PackedScene isn't a subclass of IGameObject");
        }
        
        Node spawned = prefab.Instantiate();
        IGameObject gameObject = (IGameObject)spawned;
        gameObject.IsRuntimeSpawned = true;

        if (presetKableId != null)
            gameObject.KableSetup(presetKableId);
        
        AddChild(spawned);
        
        return gameObject;
    }

    public T SpawnPrefab<T>(PackedScene? prefab, KableId? presetKableId = null) where T : IGameObject
    {
        return (T)SpawnPrefab(prefab, presetKableId);
    }
}