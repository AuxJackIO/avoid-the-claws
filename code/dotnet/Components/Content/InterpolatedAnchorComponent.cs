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
    private float _hardResetDistance = 9f;

    public override void Start(uint tick)
    {
        base.Start(tick);

        _targetModel?.TopLevel = true;
        _targetModel?.PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        
        _targetCamera?.TopLevel = true;
        _targetCamera?.PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
    }

    public override void _Process(double delta)
    {
        base._Process(delta);

        if (_anchor == null)
            return;

        Transform3D anchorTransformInterpolated = _anchor.GetGlobalTransformInterpolated();
        float clampedWeight = Mathf.Exp(-_interpolationDecay * (float)delta);
        
        if (_targetModel != null && !_targetModel.IsPhysicsInterpolatedAndEnabled())
        {
            if(_targetModel.GlobalPosition.DistanceSquaredTo(anchorTransformInterpolated.Origin) > Mathf.Pow(_hardResetDistance, 2))
            {
                _targetModel.GlobalTransform = anchorTransformInterpolated;
            }
            else
            {
                Transform3D result = _targetModel.GlobalTransform.InterpolateWith(anchorTransformInterpolated, clampedWeight);
                _targetModel.GlobalPosition = result.Origin;
                Transform3D modelTransform = _targetModel.GlobalTransform;
                modelTransform.Basis = anchorTransformInterpolated.Basis;
                _targetModel.GlobalTransform = modelTransform;
            }
        }

        if (_targetCamera != null && !_targetCamera.IsPhysicsInterpolatedAndEnabled())
        {
            if(_targetCamera.GlobalPosition.DistanceSquaredTo(anchorTransformInterpolated.Origin) > Mathf.Pow(_hardResetDistance, 2))
            {
                _targetCamera.GlobalTransform = anchorTransformInterpolated;
            }
            else
            {
                Transform3D result = _targetCamera.GlobalTransform.InterpolateWith(anchorTransformInterpolated, clampedWeight);
                _targetCamera.GlobalPosition = result.Origin;
                Transform3D modelTransform = _targetCamera.GlobalTransform;
                modelTransform.Basis = anchorTransformInterpolated.Basis;
                _targetCamera.GlobalTransform = modelTransform;
            }
        }

    }
}