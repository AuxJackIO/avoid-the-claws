#region

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AvoidClaws.code.dotnet.Attributes;
using AvoidClaws.code.dotnet.Buffs;
using AvoidClaws.code.dotnet.Components;
using AvoidClaws.code.dotnet.Components.Core;
using AvoidClaws.code.dotnet.Data.State;
using AvoidClaws.code.dotnet.Extensions;
using AvoidClaws.code.dotnet.Glue.Managers;
using AvoidClaws.code.dotnet.Networking.Data;
using AvoidClaws.code.dotnet.Services;
using Godot;

#endregion

namespace AvoidClaws.code.dotnet.Actors;

public partial class LivingActor : GameActor
{
    private Vector2 _moveInput = Vector2.Zero;
    private Vector2 _rotateInput = Vector2.Zero;
    private byte _attackInputsPacked;
    private byte _actionInputsPacked;
    
    public override bool CheckNeedsNetReconciliation(ObjectState referenceState)
    {
        if (IsServer)
            return false;

        ObjectState? historicState = GetHistoricState(referenceState.NetworkTick);

        // We never predicted this tick, so there is nothing to trust over the server
        if (historicState?.NetworkTick != referenceState.NetworkTick)
            return true;

        // Small float/physics differences between the simulations aren't worth a full re-simulation
        return !Vector3.IsEqualApprox(referenceState.PeekVector3AtIndex(0), historicState.PeekVector3AtIndex(0), ReconciliationTolerance);
    }
    protected override void HandleDiedEvent()
    {
        if (IsServer)
            TeleportTo(new Vector3(0f, -100f, 0f));
    }
    

    public void SetMovementInput(Vector2 input)
    {
        _moveInput = input;
    }

    public void SetRotationInput(Vector2 input)
    {
        _rotateInput = input;
    }

    public void SetAttackInputsPacked(byte input)
    {
        _attackInputsPacked = input;
    }

    public void SetActionInputsPacked(byte input)
    {
        _actionInputsPacked = input;
    }

    public void ResetInputs()
    {
        _moveInput = Vector2.Zero;
        _rotateInput = Vector2.Zero;
        _attackInputsPacked = 0;
        _actionInputsPacked = 0;
    }


    public override void SetClientFocused()
    {
        FpvCamera?.SetCurrent(true);
    }
    
    
#region EMPTY VIRTUAL METHODS

    protected virtual void GetDebugStringCustom(ref StringBuilder stringBuilder) { }

    protected virtual void HandleHealthChanged(HealthComponent.HealthUpdateInfo healthUpdateInfo) { }
    protected virtual void GetCurrentStateCustom(in ObjectState stateBuffer) { }
    protected virtual void SetCurrentStateCustom(in ObjectState objectState) { }
    protected virtual void ProcessInputCustom(uint processingTick) { }

#endregion
}