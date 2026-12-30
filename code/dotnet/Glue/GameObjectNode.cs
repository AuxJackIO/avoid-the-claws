#region

using System;
using System.Text;
using AvoidClaws.Data.State;
using AvoidClaws.Events;
using AvoidClaws.Glue.Managers;
using AvoidClaws.Networking.Data;
using AvoidClaws.Resources;
using AvoidClaws.Services;
using AvoidClaws.World;
using Godot;

#endregion

namespace AvoidClaws.Glue;

/// <summary> Shared base for all Game Object <see cref="IGameObject" /> nodes. Handles network identity, lifecycle & state history. </summary>
public abstract partial class GameObjectNode
    : Node3D,
      IGameObject
{
    [Inject]
    protected CoreGame Core { get; } = null!;

    [Inject]
    protected GameWorld CoreWorld { get; } = null!;

    [Inject]
    protected GameResources CoreResources { get; } = null!;

    [Inject]
    protected NetworkManager CoreNetwork { get; } = null!;

    [Inject]
    protected EventBus EventBus { get; } = null!;


    public KableId KableId { get; private set; }
    public KableConnection AuthorityConnection { get; private set; } = KableConnection.Empty;
    public uint SpawnedOnTick { get; private set; }
    public bool IsRuntimeSpawned { get; set; } = false;
    public bool CoreProcessingEnabled { get; private set; }

    public float TickDeltaTimeF => NetworkManager.TickDeltaTimeF;
    public bool Destroyed => IsQueuedForDeletion();
    protected bool IsClient => Core.Network.IsClient;
    protected bool IsServer => Core.Network.IsServer;

    private readonly ObjectState    _stateCache   = new ObjectState();
    private readonly ObjectState?[] _stateHistory = new ObjectState?[NetworkManager.MaxTickSequence];
    private          StringBuilder? _debugStringBuilder;

    public virtual void SetKableId(KableId kableId)
    {
        KableId = kableId;
    }

    public void SetAuthorityConnection(KableConnection connectionId)
    {
        AuthorityConnection = connectionId;
    }

    /// <summary> True if our client's connection is this object's <see cref="AuthorityConnection" /> </summary>
    public bool IsLogicAuthority() => AuthorityConnection == Core.Network.MyKableConnection;

    public virtual void Spawned(uint spawnedTick)
    {
        SpawnedOnTick = spawnedTick;
    }

    public virtual void Start(uint tick)
    {
        CoreProcessingEnabled = true;
    }

    public virtual void Stop(uint tick)
    {
        CoreProcessingEnabled = false;
    }

    /// <summary> Returned instance is reused, overwritten on every call </summary>
    public ObjectState GetCurrentState(uint currentTick)
    {
        WriteCurrentStateInto(_stateCache, currentTick);
        return _stateCache;
    }

    public void SetCurrentState(in ObjectState state)
    {
        state.ResetReadPositions();
        AuthorityConnection = state.AuthorityConnection;

        SetCurrentStateCustom(state);
    }

    public virtual void IngestNetworkState(in ObjectState state)
    {
        if (IsServer)
            throw new InvalidOperationException();

        GetHistorySlot(state.NetworkTick).CopyFrom(state);
    }

    public ObjectState? GetHistoricState(uint targetTick) => _stateHistory[targetTick % NetworkManager.MaxTickSequence];

    public virtual void RewindToTick(uint targetTick)
    {
        ObjectState? state = GetHistoricState(targetTick);
        if (state?.NetworkTick == targetTick)
            SetCurrentState(state);
    }

    /// <summary> Stores current state in history. On clients this is the prediction that server states get compared to. </summary>
    protected void RecordState(uint tick)
    {
        WriteCurrentStateInto(GetHistorySlot(tick), tick);
    }

    /// <summary> History slot for tick, created if missing. Each slot owns its instance. </summary>
    private ObjectState GetHistorySlot(uint tick)
    {
        return _stateHistory[tick % NetworkManager.MaxTickSequence] ??= new ObjectState();
    }

    private void WriteCurrentStateInto(ObjectState target, uint currentTick)
    {
        target.ResetCustoms();
        target.ObjectId = KableId;
        target.AuthorityConnection = AuthorityConnection;
        target.NetworkTick = currentTick;

        WriteCurrentStateIntoCustom(target);
    }

    public string GetDebugString()
    {
        _debugStringBuilder ??= new StringBuilder(100);
        _debugStringBuilder.Clear();
        _debugStringBuilder.Append("[DEBUG]\n");
        _debugStringBuilder.Append($"KableId={KableId.RawId}\n");
        _debugStringBuilder.Append($"AuthorityConnId={AuthorityConnection}\n");
        _debugStringBuilder.Append("---\n");

        GetDebugStringCustom(ref _debugStringBuilder);

        return _debugStringBuilder.ToString();
    }

#region OVERRIDABLE EMPTY METHODS

    public virtual void HandleNetTick(uint tick) { }
    public virtual void Teardown(uint tick) { }
    protected virtual void WriteCurrentStateIntoCustom(in ObjectState stateBuffer) { }
    protected virtual void SetCurrentStateCustom(in ObjectState objectState) { }
    protected virtual void GetDebugStringCustom(ref StringBuilder stringBuilder) { }

#endregion
}