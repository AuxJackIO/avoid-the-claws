using AvoidClaws.Actors;
using AvoidClaws.Services;
using AvoidClaws.Util;
using Godot;
using Microsoft.Extensions.Logging;

namespace AvoidClaws.Components.Content;

public partial class RespawnerComponent : BaseComponent
{
    [Signal]
    public delegate void RespawnTimerChangedEventHandler(GameActor gameActor, float respawnTime);
    
    [Export]
    private float _respawnTimeSeconds = 5f;

    [Inject]
    private ILogger Log { get; }

    private float _respawnTimer;

    private HealthComponent? _healthComponentRef; 

    public override void Start(uint tick)
    {
        base.Start(tick);
        if (ParentGameActor is null)
            return;

        if (_healthComponentRef is not null)
        {
            _healthComponentRef?.Died -= HandleDiedEvent;
            _healthComponentRef?.Revived -= HandleRevivedEvent;
            _healthComponentRef = null;
        }
        
        _healthComponentRef = ParentGameActor.GetComponent<HealthComponent>();
        
        if(_healthComponentRef is null)
            Log.LogError("This component is attached to an actor that has no HealthComponent attached. This component cannot function without it.");
        
        _healthComponentRef?.Died += HandleDiedEvent;
        _healthComponentRef?.Revived += HandleRevivedEvent;
    }

    public override void Stop(uint tick)
    {
        base.Stop(tick);
        _healthComponentRef?.Died -= HandleDiedEvent;
        _healthComponentRef?.Revived -= HandleRevivedEvent;
        _healthComponentRef = null;
    }

    public override void HandleNetTick(uint tick)
    {
        base.HandleNetTick(tick);

        if (_healthComponentRef is null)
            return;
        
        if (ParentGameActor is null)
            return;

        if (_respawnTimer > 0d && _healthComponentRef.IsDead)
        {
            _respawnTimer -= TickDeltaTimeF;
            EmitSignalRespawnTimerChanged(ParentGameActor, _respawnTimer);
            if (_respawnTimer <= 0f)
            {
                ParentGameActor.Respawn();
            }
        }
    }
    
    
    private void HandleDiedEvent()
    {
        if(_respawnTimeSeconds > 0f)
            _respawnTimer = _respawnTimeSeconds;
    }
    

    private void HandleRevivedEvent()
    {
        _respawnTimer = 0f;
    }
}