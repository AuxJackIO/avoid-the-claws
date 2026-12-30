#region

using System.Linq;
using AvoidClaws.Actors;
using AvoidClaws.Buffs;
using AvoidClaws.Controllers;
using AvoidClaws.Events.Networking;
using AvoidClaws.Networking.Data;
using AvoidClaws.Networking.Packets.Objects;
using AvoidClaws.Networking.Packets.State;
using AvoidClaws.Services;
using Godot;
using Microsoft.Extensions.Logging;

#endregion

namespace AvoidClaws.Glue.Core.NetworkWorld;

public partial class PlayerJoinedGlue : GameGlue
{
    [Inject]
    private ILogger Log { get; }

    [Export]
    private PackedScene? _playerActorPrefab;
    
    [Export]
    private PackedScene? _playerControllerPrefab;
    
    [Export]
    private PackedScene? _blankControllerPrefab;

    private readonly SpawnActorPacket      _spawnActorPacketReusable      = new SpawnActorPacket();
    private readonly SpawnControllerPacket _spawnControllerPacketReusable = new SpawnControllerPacket();
    private readonly NetworkStatePacket    _networkStatePacketReusable    = new NetworkStatePacket();
    private readonly MapSyncPacket         _mapSyncPacketReusable         = new MapSyncPacket();

    public override void _Ready()
    {
        base._Ready();

        Core.EventBus.Subscribe<NetPlayerJoinedEvent>(this, HandleNetJoinEvent);
    }

    private void HandleNetJoinEvent(NetPlayerJoinedEvent e)
    {
        // Clients load the map once the server tells them which one via MapSyncPacket
        if (IsClient)
            return;

        // This will be KableConnection.Server if the 'Joining Net Player' is the server player (as in, when the server first starts up)
        KableConnection newPlayerKableConnection = e.KableConnection;

        // Do this first so the client has the map (and its pre-placed objects) before any spawn/state packet refers to them
        if (newPlayerKableConnection != KableConnection.Server && Core.World.CurrentMap != null)
        {
            _mapSyncPacketReusable.MapResourcePath = Core.World.CurrentMap.ResourcePath;
            _mapSyncPacketReusable.MapObjectsChecksum = Core.World.MapObjectsChecksum;
            _mapSyncPacketReusable.AliveMapObjectIds = Core.World.AliveMapObjectIds.Select(x => x.RawId).ToArray();
            Core.Network.SendToClientReliableOrdered(_mapSyncPacketReusable, newPlayerKableConnection);
        }

        IGameObject spawnedActorNode = Core.World.SpawnPrefab(_playerActorPrefab);
        if (spawnedActorNode is not IActor spawnedActor)
        {
            Log.LogError("SpawnedActorNode is not a IActor!");
            return;
        }

        spawnedActor.SetAuthorityConnection(e.KableConnection);

        PackedScene? controllerPrefab = _blankControllerPrefab;
        if (newPlayerKableConnection == KableConnection.Server)
            controllerPrefab = _playerControllerPrefab;

        IController spawnedController = Core.World.SpawnPrefab<IController>(controllerPrefab);

        spawnedController.SetAuthorityConnection(e.KableConnection);

        if (newPlayerKableConnection != KableConnection.Server)
        {
            _spawnControllerPacketReusable.SpawnedObjectId = spawnedController.KableId;
            _spawnControllerPacketReusable.AuthorityConnection = spawnedController.AuthorityConnection;
            _spawnControllerPacketReusable.ControllerRegistryIndex = Core.Resources.GetControllerIndexFromPackedScene(_blankControllerPrefab);
            // Tell all OTHER peers to spawn a 'remote player' controller representing this new player
            Core.Network.SendToAllReliableOrdered(_spawnControllerPacketReusable, [e.KableConnection]);

            _spawnControllerPacketReusable.ControllerRegistryIndex = Core.Resources.GetControllerIndexFromPackedScene(_playerControllerPrefab);
            // Tell THIS new client to spawn a 'PlayerController'(LocalPlayer) for themselves
            Core.Network.SendToClientReliableOrdered(_spawnControllerPacketReusable, newPlayerKableConnection);

            _spawnActorPacketReusable.ActorId = spawnedActor.KableId;
            _spawnActorPacketReusable.AuthorityConnection = spawnedActor.AuthorityConnection;
            _spawnActorPacketReusable.ActorRegistryIndex = Core.Resources.GetActorIndexFromPackedScene(_playerActorPrefab);
            Core.Network.SendToAllReliableOrdered(_spawnActorPacketReusable);
        }

        if (newPlayerKableConnection != KableConnection.Server)
        {
            // Inform the new player of the current game state.
            // Including queued objects: players joining within the same tick aren't registered yet.
            foreach (IActor actor in Core.World.GameObjects.OfType<IActor>())
            {
                if (Core.World.MapObjects.ContainsKey(actor.KableId))
                    continue;
                
                if (actor.KableId != spawnedActor.KableId && actor is Node actorNode)
                {
                    _spawnActorPacketReusable.ActorId = actor.KableId;
                    _spawnActorPacketReusable.AuthorityConnection = actor.AuthorityConnection;
                    _spawnActorPacketReusable.ActorRegistryIndex = Core.Resources.GetActorIndexByPath(actorNode.SceneFilePath);
                    Core.Network.SendToClientReliableOrdered(_spawnActorPacketReusable, newPlayerKableConnection);
                }

                foreach (IBuff buff in actor.GetBuffs())
                {
                    Core.World.BuffManager.SendBuffTo(buff, e.JoinedNetTick, newPlayerKableConnection);
                }
            }

            foreach (IController controller in Core.World.GameObjects.OfType<IController>())
            {
                if (controller.KableId == spawnedController.KableId || controller is not Node controllerNode)
                    continue;

                int controllersRegistryIndex = Core.Resources.GetControllerIndexByPath(controllerNode.SceneFilePath);
                if (controllersRegistryIndex == Core.Resources.GetControllerIndexFromPackedScene(_playerControllerPrefab))
                    controllersRegistryIndex = Core.Resources.GetControllerIndexFromPackedScene(_blankControllerPrefab);

                _spawnControllerPacketReusable.SpawnedObjectId = controller.KableId;
                _spawnControllerPacketReusable.AuthorityConnection = controller.AuthorityConnection;
                _spawnControllerPacketReusable.ControllerRegistryIndex = controllersRegistryIndex;
                Core.Network.SendToClientReliableOrdered(_spawnControllerPacketReusable, newPlayerKableConnection);
            }
        }

        spawnedController.Attach(spawnedActor);

        if (newPlayerKableConnection == KableConnection.Server)
            return;

        _networkStatePacketReusable.State = Core.Network.GetStateOrCached();
        Core.Network.SendToClientReliableOrdered(_networkStatePacketReusable, newPlayerKableConnection);
    }
}