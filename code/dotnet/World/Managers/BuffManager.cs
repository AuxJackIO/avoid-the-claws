using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using AvoidClaws.code.dotnet.Actors;
using AvoidClaws.code.dotnet.Buffs;
using AvoidClaws.code.dotnet.Controllers;
using AvoidClaws.code.dotnet.Events.Lifecycle;
using AvoidClaws.code.dotnet.Networking.Data;
using AvoidClaws.code.dotnet.Networking.Packets.Objects;
using AvoidClaws.code.dotnet.Services;
using AvoidClaws.code.dotnet.Util.Exceptions;
using Godot;

namespace AvoidClaws.code.dotnet.World.Managers;

public partial class BuffManager : Node, IService
{
    [Inject]
    protected CoreGame Core { get; } = null!;

    private readonly Dictionary<KableId, IBuff> _spawnedBuffs = new();
    public IReadOnlyCollection<IBuff> SpawnedBuffs => _spawnedBuffs.AsReadOnly().Values;
    
    private readonly BuffSpawnedEvent _buffSpawnedEventReusable = new();
    private readonly SpawnBuffPacket _spawnBuffPacketReusable = new();
    private readonly DestroyObjectPacket _destroyObjectPacketReusable = new();

    internal void HandleIncomingBuff(IBuff buff)
    {
        if(buff is not Node nodeObject)
            throw new ArgumentException("Buff is not of type 'Node'");
        
        if (!_spawnedBuffs.TryAdd(buff.KableId, buff))
            return;

        _buffSpawnedEventReusable.Buff = buff;
        Core.EventBus.Publish(_buffSpawnedEventReusable);
    }

    internal void HandleOutgoingBuff(IBuff buff, uint tick)
    {
        _spawnedBuffs.Remove(buff.KableId);
    }

    /// <summary>
    ///     Called by actors after a buff is applied. Replicates it to all clients when we are the server.
    /// </summary>
    internal void HandleBuffApplied(IBuff buff, uint tick)
    {
        // Registered right away, since the buff may be looked up before the next tick
        HandleIncomingBuff(buff);

        if (Core.Network.IsServer && TryFillSpawnPacket(buff, tick))
            Core.Network.SendToAllReliableOrdered(_spawnBuffPacketReusable);
    }

    /// <summary>
    ///     Called by actors after a buff is removed. Replicates it to all clients when we are the server.
    /// </summary>
    internal void HandleBuffRemoved(IBuff buff)
    {
        if (!Core.Network.IsServer || !Core.Resources.TryGetBuffType(buff, out _))
            return;

        _destroyObjectPacketReusable.TargetObjectId = buff.KableId;
        Core.Network.SendToAllReliableOrdered(_destroyObjectPacketReusable);
    }

    /// <summary>
    ///     Tells a single client about an already applied buff
    /// </summary>
    internal void SendBuffTo(IBuff buff, uint tick, KableConnection client)
    {
        if (TryFillSpawnPacket(buff, tick))
            Core.Network.SendToClientReliableOrdered(_spawnBuffPacketReusable, client);
    }

    private bool TryFillSpawnPacket(IBuff buff, uint tick)
    {
        if (buff.ParentActor == null)
            return false;

        if (!Core.Resources.TryGetBuffType(buff, out CoreGame.BuffTypesEnum buffType))
        {
            GD.PushWarning($"{buff.GetType().Name} has no registered prefab and BuffMarker, so it only exists on the server");
            return false;
        }

        _spawnBuffPacketReusable.SpawnedBuffId = buff.KableId;
        _spawnBuffPacketReusable.OwnerActorId = buff.ParentActor.KableId;
        _spawnBuffPacketReusable.AuthorityConnectionId = buff.ParentActor.AuthorityConnectionId;
        _spawnBuffPacketReusable.BuffTypesEnum = buffType;
        _spawnBuffPacketReusable.State = buff.GetCurrentState(tick);
        return true;
    }

    public IBuff? GetById(KableId kableId)
    {
        return (IBuff?)_spawnedBuffs.FirstOrDefault(x => x.Key == kableId).Value;
    }

    public bool CheckExists(KableId kableId)
    {
        return CheckExists(kableId.Id);
    }

    public bool CheckExists(uint rawKableId)
    {
        return _spawnedBuffs.Any(x => x.Key.Id == rawKableId);
    }
}