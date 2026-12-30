#region

using AvoidClaws.Data.State;
using Godot;

#endregion

namespace AvoidClaws.Components.Content;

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

    /// <summary> Local absolute look (X = yaw, Y = pitch, values in radians). Only update when logic authority; sent as 'ControllerInputs.LookInput'. </summary>
    public Vector2 LookAngles { get; private set; } = Vector2.Zero;

    public override void Start(uint tick)
    {
        base.Start(tick);

        ParentGameActor?.PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        LookAngles                                = new Vector2(ParentGameActor?.Rotation.Y ?? 0f, _fpvCameraAnchor?.Rotation.X ?? 0f);
    }

    /// <summary> Applies networked look angles; runs on all peers and during reconciliation replay. </summary>
    public override void ProcessInput(ControllerInputs inputs, uint tickToProcess)
    {
        base.ProcessInput(inputs, tickToProcess);
        ApplyLook(inputs.LookInput);
    }

    public override void _Process(double delta)
    {
        base._Process(delta);

        if (_fpvCameraAnchor != null && ParentGameActor != null && ParentGameActor.IsLogicAuthority() && !ParentGameActor.IsPhysicsInterpolatedAndEnabled())
        {
            Vector2 look = LookAngles;
            look.X     -= _queuedCameraInputs.X * _mouseSensitivity * GLOBAL_MOUSE_SENS_MULTIPLIER;
            look.Y     -= _queuedCameraInputs.Y * _mouseSensitivity * GLOBAL_MOUSE_SENS_MULTIPLIER;
            look.Y     =  Mathf.Clamp(look.Y, Mathf.DegToRad(_minPitch), Mathf.DegToRad(_maxPitch));
            LookAngles =  look;
            ApplyLook(LookAngles);
        }

        _queuedCameraInputs = Vector2.Zero;
    }

    /// <summary> Sets actor yaw and camera anchor pitch. </summary>
    private void ApplyLook(Vector2 look)
    {
        if (ParentGameActor != null)
        {
            Node3D target = ParentGameActor;
            if (ParentGameActor.PhysicsBody != null)
                target = ParentGameActor.PhysicsBody;
            Vector3 actorRot = target.Rotation;
            actorRot.Y      = look.X;
            target.Rotation = actorRot;
        }

        if (_fpvCameraAnchor != null)
        {
            Vector3 camRot = _fpvCameraAnchor.Rotation;
            camRot.X                  = look.Y;
            _fpvCameraAnchor.Rotation = camRot;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        base._UnhandledInput(@event);
        if (@event is InputEventMouseMotion mouseMotion && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            if (_fpvCameraAnchor != null && ParentGameActor != null && ParentGameActor.IsLogicAuthority())
                _queuedCameraInputs += mouseMotion.Relative;
        }
    }
}