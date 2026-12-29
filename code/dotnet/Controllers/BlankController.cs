#region

using System;
using System.Collections.Generic;
using System.Text;
using AvoidClaws.Actors;
using AvoidClaws.Data.State;
using AvoidClaws.Glue.Managers;
using AvoidClaws.Networking.Data;
using AvoidClaws.Networking.Packets.State;
using AvoidClaws.Services;
using Godot;

#endregion

namespace AvoidClaws.Controllers;

/// <summary>
///     Serves as an API for inputs(either player inputs or NPC/AI inputs) that are forwarded onto any actors
///     that controller is attached to. 
/// </summary>
public partial class BlankController : Node, IController
{
    [Inject]
    public CoreGame Core { get; } = null!;

    private readonly List<IActor> _attachedActors = new();
    public IReadOnlyList<IActor> AttachedActors => _attachedActors.AsReadOnly();
    private readonly List<uint> _reusableUIntList = new();

    public KableId KableId { get; private set; }
    public KableConnection AuthorityConnection { get; private set; } = KableConnection.Empty;
    public uint SpawnedOnTick { get; private set; }
    public bool IsRuntimeSpawned { get; set; } = false;
    private byte _attackInputsPacked;
    private byte _actionInputsPacked;
    protected ObjectState?[] _stateHistory = new ObjectState?[NetworkManager.MaxTickSequence];
    protected ControllerInputs Inputs;

    /// <summary>
    ///     Inputs per tick. Client: our own inputs, replayed during reconciliation.
    ///     Server: inputs received from the owning client, applied on the tick they were made for.
    /// </summary>
    private readonly ControllerInputs[] _inputsByTick = new ControllerInputs[NetworkManager.MaxTickSequence];

    private uint _latestAppliedRemoteInputTick;
    internal uint LatestRemoteInputTick => _latestAppliedRemoteInputTick;
    public bool CoreProcessingEnabled { get; private set; }
    public bool ReconciliationMode { get; private set; }
    public float TickDeltaTimeF => NetworkManager.TickDeltaTimeF;
    public bool Destroyed => IsQueuedForDeletion();
    protected bool IsClient => Core.Network.IsClient;
    protected bool IsServer => Core.Network.IsServer;

    private StringBuilder _debugStringBuilder = new(100);

    private readonly ObjectState _stateCache = new();
    
    protected readonly ControllerInputsPacket ControllerInputsPacketReusable = new();
    
    public void Spawned(uint spawnedTick)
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
    


    public void SetKableId(KableId kableId)
    {
        KableId = kableId;
        ControllerInputsPacketReusable.ControllerKableId = kableId;
        KableSetupCustom(kableId);
    }

    public void SetAuthorityConnection(KableConnection connectionId)
    {
        AuthorityConnection = connectionId;
    }

    public ObjectState GetCurrentState(uint currentTick)
    {
        _stateCache.ResetCustoms();
        _stateCache.NetworkTick = currentTick;
        _stateCache.ObjectId = KableId;
        _stateCache.AuthorityConnection = AuthorityConnection;

        _stateCache.Put(Inputs.MoveInput);
        _stateCache.Put(Inputs.LookInput);
        _stateCache.Put(Inputs.AttackInputsPacked);
        _stateCache.Put(Inputs.ActionInputsPacked);

        _stateCache.Put((uint)_attachedActors.Count);
        foreach (IActor actor in _attachedActors)
        {
            _stateCache.Put(actor.KableId.RawId);
        }

        return _stateCache;
    }

    public void SetCurrentState(in ObjectState state)
    {
        ApplyState(state, true);
    }

    /// <param name="applyInputs">False keeps the current inputs; for controllers that produce their own inputs</param>
    private void ApplyState(in ObjectState state, bool applyInputs)
    {
        state.ResetReadPositions();
        AuthorityConnection = state.AuthorityConnection;

        Vector2 moveInput = state.ReadVector2();
        Vector2 lookInput = state.ReadVector2();
        byte attackInputs = state.ReadByte();
        byte actionInputs = state.ReadByte();
        if (applyInputs)
        {
            Inputs.MoveInput = moveInput;
            Inputs.LookInput = lookInput;
            Inputs.AttackInputsPacked = attackInputs;
            Inputs.ActionInputsPacked = actionInputs;
        }
        
        _reusableUIntList.Clear();
        uint attachedCount = state.ReadUInt();
        for (int i = 0; i < attachedCount; i++)
        {
            _reusableUIntList.Add(state.ReadUInt());
        }
        
        HashCode stateHash = new();
        HashCode currentHash = new();

        foreach (uint stateActorId in _reusableUIntList)
        {
            stateHash.Add(stateActorId);
        }

        foreach (IActor attachedActor in _attachedActors)
        {
            currentHash.Add(attachedActor.KableId.RawId);
        }

        if (stateHash.ToHashCode() != currentHash.ToHashCode())
        {
            _attachedActors.Clear();
            foreach (uint actorToAttachId in _reusableUIntList)
            {
                IActor? foundActor = Core.World.ActorManager.GetById(actorToAttachId);
                if (foundActor != null)
                    Attach(foundActor);
            }
        }
        
    }

    public void IngestNetworkState(in ObjectState state)
    {
        if (IsServer)
            throw new InvalidOperationException();

        (_stateHistory[state.NetworkTick % NetworkManager.MaxTickSequence] ??= new ObjectState()).CopyFrom(state);
        
        AuthorityConnection = state.AuthorityConnection;
        ApplyState(state, !IsLogicAuthority() && state.NetworkTick >= _latestAppliedRemoteInputTick);
    }

    public ObjectState? GetHistoricState(uint targetTick)
    {
        return _stateHistory[targetTick % NetworkManager.MaxTickSequence];
    }

    public void RewindToTick(uint targetTick)
    {
        ObjectState? state = GetHistoricState(targetTick);
        // Our own inputs come from the local input history instead of the (older) server view
        if (state?.NetworkTick == targetTick)
            ApplyState(state, !IsLogicAuthority());
    }

    public void ResetInputs()
    {
        Inputs.MoveInput = Vector2.Zero;
        Inputs.LookInput = Vector2.Zero;
        _attackInputsPacked = 0;
        _actionInputsPacked = 0;
    }

    public void HandleNetTick(uint tick)
    {
        if (Destroyed || !Core.Network.FinishedInitialSync)
            return;

        HandleNetTickCustom(tick);

        if (IsLogicAuthority())
        {
            // Our own inputs: remember them for replaying during reconciliation
            Inputs.NetworkTick = tick;
            _inputsByTick[tick % NetworkManager.MaxTickSequence] = Inputs;

            ControllerInputsPacketReusable.Inputs = Inputs;
            Core.Network.SendToAllReliableUnordered(ControllerInputsPacketReusable);
        }
        else if (IsServer)
        {
            if(TryGetInputsForTick(tick, out ControllerInputs remoteInputs))
            {
                // Remote client's inputs for exactly this tick. Missing ones repeat the last known inputs.
                Inputs = remoteInputs;
                _latestAppliedRemoteInputTick = tick;
            }

            ControllerInputsPacketReusable.Inputs = Inputs with { NetworkTick = tick };
            Core.Network.SendToAllReliableUnordered(ControllerInputsPacketReusable, AuthorityConnection);
        }

        _attachedActors.ForEach(x => x.ApplyControllerInputs(Inputs));

        if (IsServer)
        {
            (_stateHistory[tick % NetworkManager.MaxTickSequence] ??= new ObjectState()).CopyFrom(GetCurrentState(tick));
        }
    }

    public virtual void Attach(IActor actor)
    {
        _attachedActors.Add(actor);
    }

    public virtual void Detach(IActor actor)
    {
        _attachedActors.Remove(actor);
    }

    public IReadOnlyList<IActor> GetAttachments()
    {
        return _attachedActors.AsReadOnly();
    }


    /// <summary>
    ///     Server only: inputs sent by the owning client. Older inputs than the latest received are dropped.
    /// </summary>
    internal void ReceiveRemoteInputs(in ControllerInputs inputs)
    {
        if (inputs.NetworkTick <= _latestAppliedRemoteInputTick)
            return;

        _inputsByTick[inputs.NetworkTick % NetworkManager.MaxTickSequence] = inputs;

        // Arrived too late for its tick: still the newest inputs we know of, so use them from now on
        if (inputs.NetworkTick <= Core.Network.CurrentTick)
        {
            Inputs = inputs;
            _latestAppliedRemoteInputTick = inputs.NetworkTick;
        }
    }

    public void HandleReconciliationTick(uint tick)
    {
        if (Destroyed || !Core.Network.FinishedInitialSync)
            return;

        // Remotely owned controllers keep the server's latest known inputs, controllers we own replay what we actually pressed historically.
        if (TryGetInputsForTick(tick, out ControllerInputs recordedInputs))
            Inputs = recordedInputs;

        _attachedActors.ForEach(x => x.ApplyControllerInputs(Inputs));
    }

    private bool TryGetInputsForTick(uint tick, out ControllerInputs inputs)
    {
        inputs = _inputsByTick[tick % NetworkManager.MaxTickSequence];
        return inputs.NetworkTick == tick && tick != 0;
    }

    protected void SetInputs(ControllerInputs inputs)
    {
        Inputs = inputs;
    }

    protected ref readonly ControllerInputs GetInputs()
    {
        return ref Inputs;
    }
    
    public bool IsLogicAuthority()
    {
        return AuthorityConnection == Core.Network.MyKableConnection;
    }

    public string GetDebugString()
    {
        _debugStringBuilder.Clear();
        _debugStringBuilder.Append("[DEBUG]\n");
        _debugStringBuilder.Append($"KableId={KableId.RawId}\n");
        _debugStringBuilder.Append($"AuthorityConnId={AuthorityConnection}\n");
        _debugStringBuilder.Append("---\n");

        _debugStringBuilder.Append($"LookInput={Inputs.LookInput.ToString()}\n");
        _debugStringBuilder.Append($"MoveInput={Inputs.MoveInput.ToString()}\n");

        GetDebugStringCustom(ref _debugStringBuilder);

        return _debugStringBuilder.ToString();
    }

#region EMPTY VIRTUAL METHODS
    protected virtual void KableSetupCustom(KableId kableId) { }
    protected virtual void HandleNetTickCustom(uint tick) { }
    protected virtual void GetDebugStringCustom(ref StringBuilder stringBuilder) { }
    public virtual void Teardown(uint tick) { }

#endregion
}