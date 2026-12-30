#region

using AvoidClaws.Services;
using Godot;
using Microsoft.Extensions.Logging;

#endregion

namespace AvoidClaws.Components.Content;

public partial class FloatingHoverComponent : BaseComponent
{
    [Export]
    private float _hoverAmplitude = 1.0f;

    [Export]
    private float _hoverSpeed = 1.0f;

    [Inject]
    private ILogger Log { get; }

    private Vector3 _startPosition;

    public override void Start(uint tick)
    {
        base.Start(tick);
        ParentGameActor?.Teleported += HandleParentActorTeleported;
        HandleParentActorTeleported();
        if (ParentGameActor?.PhysicsBody is not null)
        {
            // I cant think of literally any valid reason to do this type of hover on an actor that has a PhysicsBody.
            // Log an error for now and do nothing else. It would take a **lot** of work to make this hover compatible with any PhysicsBody.
            Log.LogError("FloatingHoverComponent is attached to an actor that has a PhysicsBody. The two are incompatible.");
        }
    }

    public override void Stop(uint tick)
    {
        base.Stop(tick);
        ParentGameActor?.Teleported -= HandleParentActorTeleported;
    }

    private void HandleParentActorTeleported()
    {
        _startPosition = ParentGameActor?.GlobalPosition ?? GlobalPosition;
    }

    public override void HandleNetTick(uint tick)
    {
        base.HandleNetTick(tick);
        float offset = Mathf.Sin(tick * TickDeltaTimeF) * _hoverAmplitude;

        if (ParentGameActor is not null && ParentGameActor.PhysicsBody is null)
        {
            Vector3 tmpPos = ParentGameActor.GlobalPosition;
            tmpPos.Y                       = _startPosition.Y + offset;
            ParentGameActor.GlobalPosition = tmpPos;
        }
    }
}