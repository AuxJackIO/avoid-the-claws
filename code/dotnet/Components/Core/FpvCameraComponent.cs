using AvoidClaws.code.dotnet.Actors;
using AvoidClaws.code.dotnet.Glue.Managers;
using Godot;

namespace AvoidClaws.code.dotnet.Components.Core;

public partial class FpvCameraComponent : BaseComponent
{
#region EXPORTS
	
	[Export(PropertyHint.Range, "0.1,10,0.1")]
	private float _mouseSensitivity = 3f;
	
	[Export(PropertyHint.Range, "-90,0,5")]
	private float _minPitch = -85;
	
	[Export(PropertyHint.Range, "0,90,5")]
	private float _maxPitch = 85;

	[Export]
	private Node3D? _fpvCameraAnchor;
	
#endregion

	private const float GLOBAL_MOUSE_SENS_MULTIPLIER = 0.001f;
    
    private Vector2 _queuedCameraInputs = Vector2.Zero;

    public override void Start(uint tick)
    {
        base.Start(tick);

        LivingParentActor?.PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        
        if (_fpvCameraAnchor != null && LivingParentActor != null && !LivingParentActor.IsPhysicsInterpolatedAndEnabled())
        {
            Vector3 camRot = _fpvCameraAnchor.Rotation;
            Vector3 actorRot = LivingParentActor.Rotation;
            camRot.X -= _queuedCameraInputs.Y * _mouseSensitivity * GLOBAL_MOUSE_SENS_MULTIPLIER;
            camRot.X = Mathf.Clamp(camRot.X,  Mathf.DegToRad(_minPitch), Mathf.DegToRad(_maxPitch));
            _fpvCameraAnchor.Rotation = camRot;
				
            actorRot.Y -= _queuedCameraInputs.X * _mouseSensitivity * GLOBAL_MOUSE_SENS_MULTIPLIER;
            LivingParentActor.Rotation = actorRot;
        }
        
        _queuedCameraInputs = Vector2.Zero;
    }

    public override void _UnhandledInput(InputEvent @event)
	{
		base._UnhandledInput(@event);
		if (@event is InputEventMouseMotion mouseMotion && Input.MouseMode == Input.MouseModeEnum.Captured)
		{
			if (_fpvCameraAnchor != null && LivingParentActor != null)
			{
                _queuedCameraInputs += mouseMotion.Relative;
			}
		}
	}
}
