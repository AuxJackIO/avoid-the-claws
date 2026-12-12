#region

using System;
using System.IO;
using System.Linq;
using AvoidClaws.code.dotnet.Actors;
using AvoidClaws.code.dotnet.Buffs;
using AvoidClaws.code.dotnet.Controllers;
using AvoidClaws.code.dotnet.Events.Networking;
using AvoidClaws.code.dotnet.Networking.Data;
using AvoidClaws.code.dotnet.Networking.Packets.Objects;
using AvoidClaws.code.dotnet.Networking.Packets.State;
using Godot;

#endregion

namespace AvoidClaws.code.dotnet.Glue.Core.NetworkWorld;

public partial class PlayerJoinedGlue : GameGlue
{
    private readonly SpawnActorPacket _spawnActorPacketReusable = new();
    private readonly SpawnControllerPacket _spawnControllerPacketReusable = new();
    private readonly NetworkStatePacket _networkStatePacketReusable = new();
    private readonly MapSyncPacket _mapSyncPacketReusable = new();
    
    public override void _Ready()
    {
        base._Ready();

        Core.EventBus.Subscribe<NetPlayerJoinedEvent>(this, HandleNetJoinEvent);
    }

    private void HandleNetJoinEvent(NetPlayerJoinedEvent e)
    {
        // Clients load the map once the server tells them which one (MapSyncPacket)
        if (IsClient)
            return;

        // This will return null if the 'Joining Net Player' is actually the server itself (as in, when the server first starts up)
        KableConnection? newPlayerKableConnection = Core.Network.GetKableConnectionFromId(e.KableConnectionId);

        // First, so the client has the map (and its pre-placed objects) before any spawn/state packet refers to them
        if (newPlayerKableConnection != null && Core.World.CurrentMap != null)
        {
            _mapSyncPacketReusable.MapResourcePath = Core.World.CurrentMap.ResourcePath;
            _mapSyncPacketReusable.MapObjectsChecksum = Core.World.MapObjectsChecksum;
            _mapSyncPacketReusable.AliveMapObjectIds = Core.World.AliveMapObjectIds.ToArray();
            Core.Network.SendToClientReliableOrdered(_mapSyncPacketReusable, newPlayerKableConnection);
        }
        
        var spawnedActorNode = Core.World.SpawnPrefab(Core.Resources.ActorPrefabs.PlayerActorPrefab);
        if (spawnedActorNode is not IActor spawnedActor)
            return;
        
        spawnedActor.SetKableAuthority(e.KableConnectionId);

        PackedScene? controllerPrefab = Core.Resources.ControllerPrefabs.DummyControllerPrefab;
        if (newPlayerKableConnection == null)
        {
            controllerPrefab = Core.Resources.ControllerPrefabs.PlayerControllerPrefab;
        }
        
        IController spawnedController = Core.World.SpawnPrefab<IController>(controllerPrefab);

        spawnedController.SetKableAuthority(e.KableConnectionId);

        if (newPlayerKableConnection != null)
        {
            _spawnControllerPacketReusable.SpawnedObjectId = spawnedController.KableId;
            _spawnControllerPacketReusable.AuthorityConnectionId = spawnedController.AuthorityConnectionId;
            _spawnControllerPacketReusable.ControllerRegistryIndex = Core.Resources.GetControllerIndexFromPackedScene(Core.Resources.ControllerPrefabs.DummyControllerPrefab);
            // Tell all OTHER peers to spawn a 'remote player' controller representing this new player
            Core.Network.SendToAllReliableOrdered(_spawnControllerPacketReusable, [e.KableConnectionId]);
            
            _spawnControllerPacketReusable.ControllerRegistryIndex = Core.Resources.GetControllerIndexFromPackedScene(Core.Resources.ControllerPrefabs.PlayerControllerPrefab);
            // Tell THIS new client to spawn a 'PlayerController'(LocalPlayer) for themselves
            Core.Network.SendToClientReliableOrdered(_spawnControllerPacketReusable, newPlayerKableConnection);

            _spawnActorPacketReusable.ActorId = spawnedActor.KableId;
            _spawnActorPacketReusable.AuthorityConnectionId = spawnedActor.AuthorityConnectionId;
            _spawnActorPacketReusable.ActorRegistryIndex = Core.Resources.GetActorIndexFromPackedScene(Core.Resources.ActorPrefabs.PlayerActorPrefab);
            Core.Network.SendToAllReliableOrdered(_spawnActorPacketReusable);
        }

        // Trigger respawn on the actor immediately; as a safetynet in case of future dev mistakes implementing spawn VS. respawn code.
        spawnedActor.Respawn();
        
        if (newPlayerKableConnection != null)
        {
            // Inform the new player of the current game state.
            // Including queued objects: players joining within the same tick aren't registered yet.
            foreach (IActor actor in Core.World.ActorsIncludingQueued)
            {
                if (actor.KableId != spawnedActor.KableId && actor is Node actorNode)
                {
                    _spawnActorPacketReusable.ActorId = actor.KableId;
                    _spawnActorPacketReusable.AuthorityConnectionId = actor.AuthorityConnectionId;
                    _spawnActorPacketReusable.ActorRegistryIndex = Core.Resources.GetActorIndexByPath(actorNode.SceneFilePath);
                    Core.Network.SendToClientReliableOrdered(_spawnActorPacketReusable, newPlayerKableConnection);
                }

                foreach (IBuff buff in actor.GetBuffs())
                {
                    Core.World.Buffs.SendBuffTo(buff, e.JoinedNetTick, newPlayerKableConnection);
                }
            }

            foreach (IController controller in Core.World.ControllersIncludingQueued)
            {
                if (controller.KableId == spawnedController.KableId || controller is not Node controllerNode)
                    continue;

                int controllersRegistryIndex = Core.Resources.GetControllerIndexByPath(controllerNode.SceneFilePath);
                if (controllersRegistryIndex == Core.Resources.GetControllerIndexFromPackedScene(Core.Resources.ControllerPrefabs.PlayerControllerPrefab))
                    controllersRegistryIndex = Core.Resources.GetControllerIndexFromPackedScene(Core.Resources.ControllerPrefabs.DummyControllerPrefab);

                _spawnControllerPacketReusable.SpawnedObjectId = controller.KableId;
                _spawnControllerPacketReusable.AuthorityConnectionId = controller.AuthorityConnectionId;
                _spawnControllerPacketReusable.ControllerRegistryIndex = controllersRegistryIndex;
                Core.Network.SendToClientReliableOrdered(_spawnControllerPacketReusable, newPlayerKableConnection);
            }
        }

        spawnedController.Attach(spawnedActor);

        if (newPlayerKableConnection == null)
            return;

        _networkStatePacketReusable.State = Core.Network.GetStateOrCached();
        Core.Network.SendToClientReliableOrdered(_networkStatePacketReusable, newPlayerKableConnection);
    }
}