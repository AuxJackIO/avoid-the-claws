using Godot;

namespace AvoidClaws.code.dotnet.Components.Core;

public partial class InterpolatedAnchorComponent : BaseComponent
{
    [Export]
    private MeshInstance3D? _targetModel;

    [Export]
    private Camera3D? _targetCamera;

    [Export]
    private Marker3D? _anchor;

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

        if (_targetModel != null && !_targetModel.IsPhysicsInterpolatedAndEnabled())
        {
            _targetModel.GlobalTransform = _anchor.GetGlobalTransformInterpolated();
        }

        if (_targetCamera != null && !_targetCamera.IsPhysicsInterpolatedAndEnabled())
        {
            _targetCamera.GlobalTransform = _anchor.GetGlobalTransformInterpolated();
        }

    }
}