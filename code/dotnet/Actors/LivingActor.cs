#region

using System.Text;
using AvoidClaws.Components.Content;
using AvoidClaws.Data.State;
using AvoidClaws.Extensions;
using Godot;

#endregion

namespace AvoidClaws.Actors;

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
        return !Vector3.IsEqualApprox(referenceState.PeekVector3AtIndex(0), historicState.PeekVector3AtIndex(0), ReconciliationTolerance)
               || StatsDiffer(referenceState, historicState, StatReconciliationTolerance);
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


    public override void SetClientFocused(bool value)
    {
        FpvCamera?.SetCurrent(value);
    }
}