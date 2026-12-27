using System;
using AvoidClaws.Actors;
using Godot;

namespace AvoidClaws.Components.Content;

public partial class InterpolatedAnchorComponent : BaseComponent
{
    [Export]
    private MeshInstance3D? _targetModel;

    [Export]
    private Camera3D? _targetCamera;

    [Export]
    private Marker3D? _anchor;

    [Export(PropertyHint.Range, "1,20,1")]
    private float _interpolationDecay = 10f;

    [Export(PropertyHint.Range, "0.1,8")]
    private float _hardResetDistance = 4f;

    private Vector3 _correctionOffset = Vector3.Zero;
    private Quaternion _correctionRotation = Quaternion.Identity;

    public override void Start(uint tick)
    {
        base.Start(tick);

        _targetModel?.TopLevel = true;
        _targetModel?.PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        
        _targetCamera?.TopLevel = true;
        _targetCamera?.PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;

        _correctionOffset = Vector3.Zero;
        _correctionRotation = Quaternion.Identity;
        if (ParentGameActor is not null)
            ParentGameActor.TransformCorrected += HandleTransformCorrected;
    }

    public override void Stop(uint tick)
    {
        base.Stop(tick);
        
        _correctionOffset = Vector3.Zero;
        _correctionRotation = Quaternion.Identity;
        if (ParentGameActor is not null)
        {
            ParentGameActor.TransformCorrected -= HandleTransformCorrected;
        }
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        
        if (ParentGameActor is not null)
        {
            try
            {
                ParentGameActor.TransformCorrected -= HandleTransformCorrected;
            }
            catch
            {
                // ignored
            }
        }
    }

    public override void _Process(double delta)
    {
        base._Process(delta);

        if (_anchor == null)
            return;

        float remaining = Mathf.Exp(-_interpolationDecay * (float)delta);
        _correctionOffset *= remaining;
        _correctionRotation = Quaternion.Identity.Slerp(_correctionRotation, remaining).Normalized();

        Transform3D targetTransform = _anchor.GetGlobalTransformInterpolated();
        targetTransform.Origin += _correctionOffset;
        targetTransform.Basis = new Basis(_correctionRotation) * targetTransform.Basis;

        if (_targetModel != null && !_targetModel.IsPhysicsInterpolatedAndEnabled())
            _targetModel.GlobalTransform = targetTransform;

        if (_targetCamera != null && !_targetCamera.IsPhysicsInterpolatedAndEnabled())
            _targetCamera.GlobalTransform = targetTransform;
    }

    /// <summary>
    /// Keeps visuals where they were, offset then fades out. Large corrections (respawn, teleport) snap.
    /// </summary>
    private void HandleTransformCorrected(Vector3 positionOffset, Quaternion rotationOffset)
    {
        _correctionOffset += positionOffset;
        _correctionRotation = (_correctionRotation * rotationOffset).Normalized();
        if (_correctionOffset.LengthSquared() > _hardResetDistance * _hardResetDistance)
        {
            _correctionOffset = Vector3.Zero;
            _correctionRotation = Quaternion.Identity;
        }
    }
}
