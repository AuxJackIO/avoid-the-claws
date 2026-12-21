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

    [Export(PropertyHint.Range, "0,1,0.1")]
    private float _interpolationWeight = 0.5f;

    [Export(PropertyHint.Range, "0.1,8")]
    private float _hardResetDistance = 1f;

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

        float adjustedHardResetLimit = (_hardResetDistance / (float)Engine.GetFramesPerSecond());
        
        if (_targetModel != null && !_targetModel.IsPhysicsInterpolatedAndEnabled())
        {
            if(_targetModel.GlobalPosition.DistanceSquaredTo(anchorTransformInterpolated.Origin) > Mathf.Pow(adjustedHardResetLimit, 2))
            {
                _targetModel.GlobalTransform = anchorTransformInterpolated;
            }
            else
            {
                _targetModel.GlobalTransform = _targetModel.GlobalTransform.InterpolateWith(_anchor.GetGlobalTransformInterpolated(), _interpolationWeight);
            }
        }

        if (_targetCamera != null && !_targetCamera.IsPhysicsInterpolatedAndEnabled())
        {
            if(_targetCamera.GlobalPosition.DistanceSquaredTo(anchorTransformInterpolated.Origin) > Mathf.Pow(adjustedHardResetLimit, 2))
            {
                _targetCamera.GlobalTransform = anchorTransformInterpolated;
            }
            else
            {
                _targetCamera.GlobalTransform = _targetCamera.GlobalTransform.InterpolateWith(_anchor.GetGlobalTransformInterpolated(), _interpolationWeight);
            }
        }

    }
}