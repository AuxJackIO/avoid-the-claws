using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using AvoidClaws.code.dotnet.Actors;
using AvoidClaws.code.dotnet.Buffs;
using AvoidClaws.code.dotnet.Controllers;
using AvoidClaws.code.dotnet.Events.Lifecycle;
using AvoidClaws.code.dotnet.Networking.Data;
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

    internal void HandleIncomingBuff(IBuff buff)
    {
        if(buff is not Node nodeObject)
            throw new ArgumentException("Buff is not of type 'Node'");
        
        _spawnedBuffs.TryAdd(buff.KableId, buff);
        _buffSpawnedEventReusable.Buff = buff;
        Core.EventBus.Publish(_buffSpawnedEventReusable);
    }

    internal void HandleOutgoingBuff(IBuff buff, uint tick)
    {
        _spawnedBuffs.Remove(buff.KableId);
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