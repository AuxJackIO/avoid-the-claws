#region

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AvoidClaws.Actors;
using AvoidClaws.Buffs;
using AvoidClaws.Components;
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
using Godot.Collections;
using Microsoft.Extensions.Logging;

#endregion

namespace AvoidClaws.World;

/// <summary> Represents and manages the current 3D game world as a whole </summary>
public partial class GameWorld
    : Node3D,
      IService
{
    [Export]
    public Camera3D? DefaultSpectatorCamera { get; private set; }

    [Export]
    public ActorManager ActorManager { get; private set; } = null!;

    [Export]
    public ControllerManager ControllerManager { get; private set; } = null!;

    [Export]
    public BuffManager BuffManager { get; private set; } = null!;

    [Export]
    public Node3D LevelRoot { get; private set; } = null!;

    [Inject]
    protected CoreGame Core { get; } = null!;

    [Inject]
    private ILogger<GameWorld> Log { get; } = null!;

    private uint     _latestNetworkTick                    = 0;
    private bool     _lastNetworkTickWasReconciliationMode = false;
    private Shape3D? _findSpawnPosBoxShapeDefault;


    private readonly System.Collections.Generic.Dictionary<KableId, IGameObject> _gameObjectsByKableId = new System.Collections.Generic.Dictionary<KableId, IGameObject>();
    public IEnumerable<IGameObject> GameObjects => _gameObjectsByKableId.Values;
    public IEnumerable<IGameObject> ActivatedGameObjects => ActivatedActors.Concat<IGameObject>(ActivatedControllers).Concat(MapObjects.Values).Distinct();
    public IEnumerable<IActor> ActivatedActors => ActorManager.SpawnedActors;
    public IEnumerable<IController> ActivatedControllers => ControllerManager.SpawnedControllers;

    private readonly OrderedDictionary<KableId, IGameObject> _gameObjectsQueuedToStartNextTick = new OrderedDictionary<KableId, IGameObject>();


    private readonly DestroyObjectPacket      _destroyObjectPacketReusable      = new DestroyObjectPacket();
    private readonly GameObjectDespawnedEvent _gameObjectDespawnedEventReusable = new GameObjectDespawnedEvent();

#region MAP OBJECTS

    /// <summary> The map currently loaded through <see cref="ChangeMapTo" /> </summary>
    public PackedScene? CurrentMap { get; private set; }

    private Node? _currentMapRoot;

    /// <summary>
    ///     <para> A hash of the currently loaded map's 'ResourcePath' string (its prefab files path in the Godot Editor). </para>
    ///     <para> The value is calculated and set in <see cref="ChangeMapTo" />. </para>
    /// </summary>
    private ulong _mapSeed;

    /// <summary>
    ///     <para> IGameObjects that came with the map (placed in the editor), indexed by their KableId. </para>
    ///     <para>
    ///         Each object's KableId is calculated from the map prefab via it's ResourcePath and scene tree location, so the map object KableId's are identical on every server and client
    ///         running the same map.
    ///     </para>
    /// </summary>
    private readonly System.Collections.Generic.Dictionary<KableId, IGameObject> _mapObjects = new System.Collections.Generic.Dictionary<KableId, IGameObject>();

    public IReadOnlyDictionary<KableId, IGameObject> MapObjects => _mapObjects;

    /// <summary> Hash of the map + every map object id it contained when loaded. Equal on all clients with the same map. </summary>
    public ulong MapObjectsChecksum { get; private set; }

    /// <summary> Map objects that still exist in-world (not destroyed since the map was loaded) </summary>
    public IEnumerable<KableId> AliveMapObjectIds =>
        _mapObjects
           .Where(x => x.Value is not Node node || (IsInstanceValid(node) && !IsBeingDeleted(node)))
           .Select(x => x.Key);

#endregion

    /// <summary>
    ///     <para> [!] INTERNAL SYSTEMS USE ONLY [!] </para>
    /// </summary>
    public override void _EnterTree()
    {
        base._EnterTree();

        GetTree().NodeAdded += OnNodeAdded;
        GetTree().NodeRemoved += OnNodeRemoved;

        _findSpawnPosBoxShapeDefault = new BoxShape3D { Size = new Vector3(2f, 2f, 2f) };
    }

    /// <summary>
    ///     <para> [!] INTERNAL SYSTEMS USE ONLY [!] </para>
    /// </summary>
    public override void _ExitTree()
    {
        GetTree().NodeAdded -= OnNodeAdded;
        GetTree().NodeRemoved -= OnNodeRemoved;
    }

    /// <summary> Properly removes all <see cref="IGameObject" /> in the world, then destroys the map. </summary>
    public void ResetWorld()
    {
        List<IGameObject> objectsToDestroy = new List<IGameObject>();
        objectsToDestroy.AddRange(GameObjects.Where(x => x is not IComponent and not IBuff { ParentActor: not null }));

        foreach (IGameObject gameObject in objectsToDestroy)
        {
            gameObject.Stop(Core.Network.CurrentTick);
            gameObject.Teardown(Core.Network.CurrentTick);
            if (gameObject is Node node)
                node.QueueFree();
        }

        foreach (Node childNode in LevelRoot.GetChildren())
        {
            childNode.QueueFree();
        }

        _gameObjectsQueuedToStartNextTick.Clear();
        CurrentMap = null;
        _currentMapRoot = null;
        _mapObjects.Clear();
        MapObjectsChecksum = 0;
    }

    /// <summary> Destroys the object with the given KableId </summary>
    public void DestroyObject(KableId kableId)
    {
        IGameObject? target = FindGameObjectIncludingQueued(kableId);
        if (target == null)
            return;

        _gameObjectsQueuedToStartNextTick.Remove(kableId);

        DestroyObject(target);
    }

    /// <summary>
    ///     Like <see cref="GetGameObject(KableId)" />, but also finds objects that only get registered on the next tick, and map objects the world managers don't track (e.g. components
    ///     placed in the map)
    /// </summary>
    public IGameObject? FindGameObjectIncludingQueued(KableId kableId) =>
        GetGameObject(kableId)
     ?? _gameObjectsQueuedToStartNextTick.GetValueOrDefault(kableId)
     ?? _mapObjects.GetValueOrDefault(kableId);

    /// <summary> Safely tears down and then destroys/frees the given game object. </summary>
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
        T? found = default;

        found ??= (T?)ActorManager.GetActorById(kableId);
        found ??= (T?)ControllerManager.GetById(kableId);
        found ??= (T?)BuffManager.GetById(kableId);

        return found;
    }

    public IGameObject? GetGameObject(KableId kableId) => GetGameObject<IGameObject>(kableId);

    /// <summary> Also finds actors that were spawned but only get registered on the next tick </summary>
    public IActor? FindActorIncludingQueued(KableId kableId) =>
        ActorManager.GetActorById(kableId)
     ?? _gameObjectsQueuedToStartNextTick.GetValueOrDefault(kableId) as IActor;

    public bool DoesKableIdExist(KableId kableId) => _gameObjectsByKableId.ContainsKey(kableId);

    public bool DoesKableIdExist(uint rawKableId) => DoesKableIdExist(new KableId(rawKableId));


    /// <summary>
    ///     Calculates KableId that is derived from the nearest ancestor that has an id (an IGameObject, or the map root) plus the relative node path, so instantiating the same map prefab
    ///     calculates the same KableId on the server and every client for that specific object pre-placed onto the map prefab file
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
            {
                anchor = anchor.GetParent();
            }

            if (anchor == null || anchor == this)
                return Core.GenerateUniqueKableId();

            seed = anchor == _currentMapRoot ? _mapSeed : ((IGameObject)anchor).KableId.RawId;
        }

        string key = $"{seed}/{anchor.GetPathTo(node)}";
        uint id = (uint)HashHelper.FastHash(key);
        for (int attempt = 1; id == 0 || IsKableIdTaken(id); attempt++)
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

    private bool IsKableIdTaken(uint rawKableId) =>
        FindGameObjectIncludingQueued(new KableId(rawKableId)) is { } existing
     && !(existing is Node node && (!IsInstanceValid(node) || IsBeingDeleted(node)));

    /// <summary> The node or one of its ancestors is queued for deletion </summary>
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
            gameObject.SetKableId(DeriveKableId(node));

        if (_gameObjectsQueuedToStartNextTick.GetValueOrDefault(gameObject.KableId) != gameObject)
        {
            gameObject.SetAuthorityConnection(Core.Network.GetServerConnection());
            _gameObjectsQueuedToStartNextTick[gameObject.KableId] = gameObject;
        }

        _gameObjectsByKableId[gameObject.KableId] = gameObject;
    }

    private void OnNodeRemoved(Node node)
    {
        if (node is not IGameObject gameObject)
            return;

        // Reparenting also removes from the tree, only drop map objects that are really going away
        if (IsBeingDeleted(node) && _mapObjects.GetValueOrDefault(gameObject.KableId) == gameObject)
            _mapObjects.Remove(gameObject.KableId);

        if (!gameObject.KableId.IsValid)
            return;

        gameObject.Stop(_latestNetworkTick);

        switch (node)
        {
            case IActor actor:
            {
                ActorManager.HandleOutgoingActor(actor, _latestNetworkTick);
                break;
            }
            case IController controller:
            {
                ControllerManager.HandleOutgoingController(controller, _latestNetworkTick);
                break;
            }
            case IBuff buff:
            {
                BuffManager.HandleOutgoingBuff(buff, _latestNetworkTick);
                break;
            }
        }

        _gameObjectDespawnedEventReusable.GameObject = gameObject;
        Core.EventBus.Publish(_gameObjectDespawnedEventReusable);

        gameObject.Teardown(_latestNetworkTick);

        if (_gameObjectsByKableId.GetValueOrDefault(gameObject.KableId) == gameObject)
            _gameObjectsByKableId.Remove(gameObject.KableId);
    }


    internal void ProcessNetTick(uint tick, bool isReconciliation = false)
    {
        _latestNetworkTick = tick;

        // Indexed because starting an object can spawn (and so queue) more objects
        for (int i = 0; i < _gameObjectsQueuedToStartNextTick.Count; i++)
        {
            IGameObject gameObject = _gameObjectsQueuedToStartNextTick.GetAt(i).Value;

            if (gameObject is Node queuedNode && (!IsInstanceValid(queuedNode) || !queuedNode.IsInsideTree() || queuedNode.IsQueuedForDeletion()))
                continue;

            if (!gameObject.IsRuntimeSpawned && gameObject is Node queuedMapNode)
            {
                if (_currentMapRoot != null && (queuedMapNode == _currentMapRoot || _currentMapRoot.IsAncestorOf(queuedMapNode)))
                    _mapObjects[gameObject.KableId] = gameObject;
            }

            gameObject.Spawned(_latestNetworkTick);

            switch (gameObject)
            {
                case IActor actor:
                {
                    ActorManager.HandleIncomingActor(actor);
                    break;
                }
                case IController controller:
                {
                    ControllerManager.HandleIncomingController(controller);
                    break;
                }
                case IBuff buff:
                {
                    BuffManager.HandleIncomingBuff(buff);
                    break;
                }
            }

            gameObject.Start(_latestNetworkTick);
        }

        _gameObjectsQueuedToStartNextTick.Clear();

        foreach (IController controller in ControllerManager.SpawnedControllers)
        {
            if (isReconciliation)
                controller.HandleReconciliationTick(tick);
            else
                controller.HandleNetTick(tick);
        }

        foreach (IActor actor in ActorManager.SpawnedActors)
        {
            actor.HandleNetTick(tick);
        }

        Core.StepPhysics3D(NetworkManager.TickDeltaTime);

        if (!isReconciliation)
        {
            Core.FlushPhysics3D();
            foreach (IActor actor in ActorManager.SpawnedActors)
            {
                // If the actor is a GameActor, and has a valid PhysicsBody property
                if (actor is GameActor { PhysicsBody: not null } gameActor)
                    gameActor.ForceUpdateTransform();
            }

            foreach (GameActor actor in ActorManager.SpawnedActors.OfType<GameActor>())
            {
                actor.HandlePhysicsStepped(tick, false);
            }

            if (_lastNetworkTickWasReconciliationMode)
            {
                _lastNetworkTickWasReconciliationMode = false;
                foreach (IActor actor in ActorManager.SpawnedActors)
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
            foreach (GameActor actor in ActorManager.SpawnedActors.OfType<GameActor>())
            {
                actor.HandlePhysicsStepped(tick, true);
            }

            _lastNetworkTickWasReconciliationMode = true;
        }
    }

    public void ChangeMapTo(PackedScene map)
    {
        ResetWorld();

        Node? mapNode = map.Instantiate();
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
                _mapObjects[gameObject.KableId] = gameObject;
        }

        List<byte> checksumInput = new List<byte>(Encoding.UTF8.GetBytes(map.ResourcePath));
        foreach (KableId id in _mapObjects.Keys.Order())
        {
            checksumInput.AddRange(BitConverter.GetBytes(id.RawId));
        }

        MapObjectsChecksum = HashHelper.FastHash(checksumInput.ToArray());
    }

    /// <summary> True if an IGameObject sits between node and root (node is owned by it, e.g. an actor's component) </summary>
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
        {
            currentList.AddRange(GetAllDescendantsOf(child));
        }

        return currentList;
    }

    public IEnumerable<IGameObject> GetAllOwnedBy(KableConnection kableConnection)
    {
        return GameObjects.Where(x => x.AuthorityConnection == kableConnection).ToList().AsReadOnly();
    }

    public bool IsMapObject(GameActor actor) => IsMapObject(actor.KableId);
    public bool IsMapObject(KableId kableId) => _mapObjects.ContainsKey(kableId);


    public IGameObject SpawnPrefab(PackedScene? prefab, KableId? presetKableId = null)
    {
        if (prefab == null || !prefab.CanInstantiate())
            throw new InvalidPrefabException();

        if (presetKableId?.RawId < 1)
            presetKableId = null;

        if (!typeof(IGameObject).IsAssignableFrom(prefab.GetRootNodeType()))
            throw new InvalidPrefabException("Given PackedScene isn't a subclass of IGameObject");

        Node spawned = prefab.Instantiate();
        IGameObject gameObject = (IGameObject)spawned;
        gameObject.IsRuntimeSpawned = true;

        if (presetKableId != null)
            gameObject.SetKableId(presetKableId.Value);

        AddChild(spawned);

        return gameObject;
    }

    public T SpawnPrefab<T>(PackedScene? prefab, KableId? presetKableId = null) where T : IGameObject => (T)SpawnPrefab(prefab, presetKableId);


    public Vector3 FindRandomSpawnPosition()
    {
        if (!TryFindRandomSpawnPosition(out Vector3 spawnPos))
            spawnPos = new Vector3(0f, 10f, 0f);
        return spawnPos;
    }

    /// <summary>
    ///     Tries to find a spawn position in the world by continuing to try ray-casting down from a random position in the world until it hits terrain or exceeds maxTries.
    /// </summary>
    public bool TryFindRandomSpawnPosition(out Vector3 result)
    {
        result = Vector3.Zero;
        Vector3 spawnPos = Vector3.Zero;
        int tries = 0;
        const int maxTries = 20;
        const float spawnRange = 40f;
        const float spawnYOverride = 30f;
        const float rayLength = 50f;

        while (tries < maxTries)
        {
            tries++;
            spawnPos = GetRandomWorldPosition(spawnRange, spawnYOverride);
            Vector3 rayEndPos = spawnPos + (Vector3.Down * rayLength);
            PhysicsDirectSpaceState3D spaceState = GetWorld3D().DirectSpaceState;
            PhysicsRayQueryParameters3D? rayQuery = PhysicsRayQueryParameters3D.Create(spawnPos, rayEndPos, (uint)LayerNames.Physics3D.Terrain);
            Dictionary resultData = spaceState.IntersectRay(rayQuery);
            if (resultData.Count < 1)
                continue;

            Vector3 hitPos = (Vector3)resultData["position"];

            PhysicsShapeQueryParameters3D? boxQuery = new PhysicsShapeQueryParameters3D();
            boxQuery.CollisionMask = (uint)LayerNames.Physics3D.MapObjects;
            boxQuery.Shape = _findSpawnPosBoxShapeDefault;
            Transform3D tmpTransform = Transform3D.Identity;
            tmpTransform.Origin = hitPos;
            tmpTransform.Origin.Y += 1f;

            boxQuery.Transform = tmpTransform;

            // Any array/dictionary/list that directly interacts with Godot Engine has to be the 'Godot.Collections.*' one
            Array<Dictionary>? boxQueryResult = spaceState.IntersectShape(boxQuery);

            if (boxQueryResult.Count > 0)
                continue;

            spawnPos = hitPos;
            break;
        }

        if (tries >= maxTries)
            return false;

        result = spawnPos;
        return true;
    }

    public Vector3 GetRandomWorldPosition(float range, float? yValOverride = null)
    {
        float xVal = (Core.Random.NextSingle() * -range) + (Core.Random.NextSingle() * range);
        yValOverride ??= (Core.Random.NextSingle() * -range) + (Core.Random.NextSingle() * range);
        float zVal = (Core.Random.NextSingle() * -range) + (Core.Random.NextSingle() * range);

        return new Vector3(xVal, yValOverride.Value, zVal);
    }
}