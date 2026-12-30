#region

using System;
using System.Collections.Generic;
using System.Text;
using AvoidClaws.Actors;
using AvoidClaws.Data.State;
using AvoidClaws.Glue;
using AvoidClaws.Glue.Managers;
using AvoidClaws.Networking.Data;
using AvoidClaws.Networking.Packets.State;
using Godot;

#endregion

namespace AvoidClaws.Controllers;

/// <summary> Serves as an API for inputs(either player inputs or NPC/AI inputs) that are forwarded onto any actors that controller is attached to. </summary>
public partial class BlankController
    : GameObjectNode,
      IController
{
    private readonly List<IActor>          _attachedActors = new List<IActor>();
    public           IReadOnlyList<IActor> AttachedActors => _attachedActors.AsReadOnly();
    private readonly List<uint>            _reusableUIntList = new List<uint>();

    private   byte             _attackInputsPacked;
    private   byte             _actionInputsPacked;
    protected ControllerInputs Inputs;

    /// <summary>
    ///     Inputs per tick. Client: our own inputs, replayed during reconciliation. Server: inputs received from the owning client, applied on the tick they were made for.
    /// </summary>
    private readonly ControllerInputs[] _inputsByTick = new ControllerInputs[NetworkManager.MaxTickSequence];

    private  uint _latestAppliedRemoteInputTick;
    internal uint LatestRemoteInputTick => _latestAppliedRemoteInputTick;
    public   bool ReconciliationMode    { get; private set; }

    protected readonly ControllerInputsPacket ControllerInputsPacketReusable = new ControllerInputsPacket();

    public override void SetKableId(KableId kableId)
    {
        base.SetKableId(kableId);
        ControllerInputsPacketReusable.ControllerKableId = kableId;
        KableSetupCustom(kableId);
    }

    protected override void WriteCurrentStateIntoCustom(in ObjectState stateBuffer)
    {
        base.WriteCurrentStateIntoCustom(stateBuffer);

        stateBuffer.PutInputs(Inputs);

        stateBuffer.Put((uint)_attachedActors.Count);
        foreach (IActor actor in _attachedActors)
        {
            stateBuffer.Put(actor.KableId.RawId);
        }
    }

    protected override void SetCurrentStateCustom(in ObjectState objectState)
    {
        base.SetCurrentStateCustom(objectState);
        ReadControllerState(objectState, true);
    }

    /// <param name="applyInputs"> False keeps the current inputs; for controllers that produce their own inputs </param>
    private void ApplyState(in ObjectState state, bool applyInputs)
    {
        state.ResetReadPositions();
        SetAuthorityConnection(state.AuthorityConnection);
        ReadControllerState(state, applyInputs);
    }

    private void ReadControllerState(in ObjectState state, bool applyInputs)
    {
        ControllerInputs stateInputs = Inputs;
        state.ReadInputsInto(ref stateInputs);
        if (applyInputs)
            Inputs = stateInputs;

        _reusableUIntList.Clear();
        uint attachedCount = state.ReadUInt();
        for (int i = 0; i < attachedCount; i++)
        {
            _reusableUIntList.Add(state.ReadUInt());
        }

        HashCode stateHash   = new HashCode();
        HashCode currentHash = new HashCode();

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
                IActor? foundActor = Core.World.ActorManager.GetActorById(actorToAttachId);
                if (foundActor != null)
                    Attach(foundActor);
            }
        }
    }

    public override void IngestNetworkState(in ObjectState state)
    {
        base.IngestNetworkState(state);

        SetAuthorityConnection(state.AuthorityConnection);
        ApplyState(state, !IsLogicAuthority() && state.NetworkTick >= _latestAppliedRemoteInputTick);
    }

    public override void RewindToTick(uint targetTick)
    {
        ObjectState? state = GetHistoricState(targetTick);
        // Our own inputs come from the local input history instead of the (older) server view
        if (state?.NetworkTick == targetTick)
            ApplyState(state, !IsLogicAuthority());
    }

    public void ResetInputs()
    {
        Inputs.MoveInput          = Vector2.Zero;
        Inputs.LookInput          = Vector2.Zero;
        Inputs.AttackInputsPacked = 0;
        Inputs.ActionInputsPacked = 0;
    }

    public override void HandleNetTick(uint tick)
    {
        if (Destroyed || !Core.Network.FinishedInitialSync)
            return;

        HandleNetTickCustom(tick);

        if (IsLogicAuthority())
        {
            // Our own inputs: remember them for replaying during reconciliation
            Inputs.NetworkTick                                   = tick;
            _inputsByTick[tick % NetworkManager.MaxTickSequence] = Inputs;

            ControllerInputsPacketReusable.Inputs = Inputs;
            Core.Network.SendToAllReliableUnordered(ControllerInputsPacketReusable);
        }
        else if (IsServer)
        {
            if (TryGetInputsForTick(tick, out ControllerInputs remoteInputs))
            {
                // Remote client's inputs for exactly this tick. Missing ones repeat the last known inputs.
                Inputs                        = remoteInputs;
                _latestAppliedRemoteInputTick = tick;
            }

            ControllerInputsPacketReusable.Inputs = Inputs with { NetworkTick = tick };
            Core.Network.SendToAllReliableUnordered(ControllerInputsPacketReusable, AuthorityConnection);
        }

        _attachedActors.ForEach(x => x.ApplyControllerInputs(Inputs));

        if (IsServer)
            RecordState(tick);
    }

    public virtual void Attach(IActor actor)
    {
        _attachedActors.Add(actor);
    }

    public virtual void Detach(IActor actor)
    {
        _attachedActors.Remove(actor);
    }

    public IReadOnlyList<IActor> GetAttachments() => _attachedActors.AsReadOnly();


    /// <summary> Server only: inputs sent by the owning client. Older inputs than the latest received are dropped. </summary>
    internal void ReceiveRemoteInputs(in ControllerInputs inputs)
    {
        if (inputs.NetworkTick <= _latestAppliedRemoteInputTick)
            return;

        _inputsByTick[inputs.NetworkTick % NetworkManager.MaxTickSequence] = inputs;

        // Arrived too late for its tick: still the newest inputs we know of, so use them from now on
        if (inputs.NetworkTick <= Core.Network.CurrentTick)
        {
            Inputs                        = inputs;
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

    protected ref readonly ControllerInputs GetInputs() => ref Inputs;

    protected override void GetDebugStringCustom(ref StringBuilder stringBuilder)
    {
        base.GetDebugStringCustom(ref stringBuilder);
        stringBuilder.Append($"LookInput={Inputs.LookInput.ToString()}\n");
        stringBuilder.Append($"MoveInput={Inputs.MoveInput.ToString()}\n");
    }

#region EMPTY VIRTUAL METHODS

    protected virtual void KableSetupCustom(KableId kableId) { }
    protected virtual void HandleNetTickCustom(uint tick)    { }

#endregion
}