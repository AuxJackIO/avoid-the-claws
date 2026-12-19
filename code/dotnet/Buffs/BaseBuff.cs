using System;
using AvoidClaws.Actors;
using AvoidClaws.Attributes;
using AvoidClaws.Data.State;
using AvoidClaws.Glue.Managers;
using AvoidClaws.Networking.Data;
using AvoidClaws.Services;
using AvoidClaws.Stats;
using Godot;

namespace AvoidClaws.Buffs;

public abstract partial class BaseBuff : Node, IBuff
{
    [Inject]
    public CoreGame Core { get; } = null!;
    
    public KableId KableId { get; private set; }
    public uint SpawnedOnTick { get; private set; }
    public bool IsRuntimeSpawned { get; set; } = false;
    public IActor? ParentActor { get; private set; }
    public bool CoreProcessingEnabled { get; private set; }
    
    private bool _isDirty = false;
    public bool IsDirty => _isDirty || IsQueuedForDeletion();

    protected float TickDeltaTimeF => NetworkManager.TickDeltaTimeF;
    protected bool IsClient => Core.Network.IsClient;
    protected bool IsServer => Core.Network.IsServer;

    protected bool ReconciliationMode => ParentActor?.ReconciliationMode ?? false;

    private readonly ObjectState _stateCache = new();
    
    private readonly ObjectState[] _stateHistory = new ObjectState[NetworkManager.MaxTickSequence];
    public KableConnectionId AuthorityConnectionId { get; private set; } = KableConnectionId.Server;

    
    public void KableSetup(KableId kableId)
    {
        KableId = kableId;
    }

    public virtual void Spawned(uint spawnedTick)
    {
        SpawnedOnTick = spawnedTick;
        for (int i = 0; i < _stateHistory.Length; i++)
        {
            _stateHistory[i] = new ObjectState();
        }
    }

    public virtual void Start(uint tick)
    {
        CoreProcessingEnabled = true;
    }

    public virtual void Stop(uint tick)
    {
        CoreProcessingEnabled = false;
    }
    public void OnAttachedHandler(IActor parentActor, uint tick)
    {
        ParentActor = parentActor;
        OnAttachedCustom(tick);
    }

    public void OnDetachedHandler(uint tick)
    {
        ParentActor = null;
        _isDirty = true;
        OnDetachedCustom(tick);
    }

    private void WriteStateInto(ObjectState target, uint currentTick)
    {
        target.ResetCustoms();
        target.ObjectId = KableId;
        target.AuthorityConnectionId = AuthorityConnectionId;
        target.NetworkTick = currentTick;

        GetCurrentStateCustom(target);
    }

    public ObjectState GetCurrentState(uint currentTick)
    {
        WriteStateInto(_stateCache, currentTick);
        return _stateCache;
    }

    public void SetCurrentState(in ObjectState state)
    {
        state.ResetReadPositions();
        AuthorityConnectionId = state.AuthorityConnectionId;
        
        SetCurrentStateCustom(state);
    }
    public void IngestNetworkState(in ObjectState state)
    {
        if (IsServer)
            throw new InvalidOperationException();

        _stateHistory[state.NetworkTick % NetworkManager.MaxTickSequence] = state;
    }

    public ObjectState GetHistoricState(uint targetTick)
    {
        return _stateHistory[targetTick % NetworkManager.MaxTickSequence];
    }

    public void RewindToTick(uint targetTick)
    {
        SetCurrentState(GetHistoricState(targetTick));
    }

    public void SetKableAuthority(KableConnectionId connectionId)
    {
        AuthorityConnectionId = connectionId;
    }

#region OVERRIDABLE EMPTY METHODS
    
    protected virtual void GetCurrentStateCustom(in ObjectState stateBuffer) { }
    protected virtual void SetCurrentStateCustom(in ObjectState objectState) { }
    protected virtual void OnAttachedCustom(uint tick) { }
    protected virtual void OnDetachedCustom(uint tick) { }
    public virtual void RegisterAttributes(ActorAttributeSet attributes) { }
    public virtual void RegisterStats(ActorStatSet stats) { }
    public virtual void HandleNetTick(uint tick) { }
    public virtual void ProcessInput(ControllerInputs inputs, uint tickToProcess) { }
    public virtual void Teardown(uint tick) { }

#endregion
}