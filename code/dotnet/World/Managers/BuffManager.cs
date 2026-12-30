#region

using System;
using System.Collections.Generic;
using AvoidClaws.Buffs;
using AvoidClaws.Events.Lifecycle;
using AvoidClaws.Networking.Data;
using AvoidClaws.Networking.Packets.Objects;
using AvoidClaws.Services;
using Godot;

#endregion

namespace AvoidClaws.World.Managers;

public partial class BuffManager
    : Node,
      IService
{
    [Inject]
    protected CoreGame Core { get; } = null!;

    private readonly Dictionary<KableId, IBuff> _spawnedBuffs = new Dictionary<KableId, IBuff>();
    public           IReadOnlyCollection<IBuff> SpawnedBuffs => _spawnedBuffs.AsReadOnly().Values;

    private readonly BuffSpawnedEvent    _buffSpawnedEventReusable    = new BuffSpawnedEvent();
    private readonly SpawnBuffPacket     _spawnBuffPacketReusable     = new SpawnBuffPacket();
    private readonly DestroyObjectPacket _destroyObjectPacketReusable = new DestroyObjectPacket();

    internal void HandleIncomingBuff(IBuff buff)
    {
        if (buff is not Node nodeObject)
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

    /// <summary> Called by actors after a buff is applied. Replicates it to all clients when we are the server. </summary>
    internal void HandleBuffApplied(IBuff buff, uint tick)
    {
        // Registered right away, since the buff may be looked up before the next tick
        HandleIncomingBuff(buff);

        if (Core.Network.IsServer && TryFillSpawnPacket(buff, tick))
            Core.Network.SendToAllReliableOrdered(_spawnBuffPacketReusable);
    }

    /// <summary> Called by actors after a buff is removed. Replicates it to all clients when we are the server. </summary>
    internal void HandleBuffRemoved(IBuff buff)
    {
        if (!Core.Network.IsServer)
            return;

        _destroyObjectPacketReusable.TargetObjectId = buff.KableId;
        Core.Network.SendToAllReliableOrdered(_destroyObjectPacketReusable);
    }

    /// <summary> Tells a single client about an already applied buff </summary>
    internal void SendBuffTo(IBuff buff, uint tick, KableConnection client)
    {
        if (TryFillSpawnPacket(buff, tick))
            Core.Network.SendToClientReliableOrdered(_spawnBuffPacketReusable, client);
    }

    private bool TryFillSpawnPacket(IBuff buff, uint tick)
    {
        if (buff.ParentActor == null || buff is not Node buffNode)
            return false;

        _spawnBuffPacketReusable.SpawnedBuffId       = buff.KableId;
        _spawnBuffPacketReusable.OwnerActorId        = buff.ParentActor.KableId;
        _spawnBuffPacketReusable.AuthorityConnection = buff.ParentActor.AuthorityConnection;
        _spawnBuffPacketReusable.BuffRegistryIndex   = Core.Resources.GetBuffIndexByPath(buffNode.SceneFilePath);
        _spawnBuffPacketReusable.State               = buff.GetCurrentState(tick);
        return true;
    }

    public IBuff? GetById(KableId kableId) => _spawnedBuffs.GetValueOrDefault(kableId);

    public bool CheckExists(KableId kableId) => _spawnedBuffs.ContainsKey(kableId);

    public bool CheckExists(uint rawKableId) => CheckExists(new KableId(rawKableId));
}