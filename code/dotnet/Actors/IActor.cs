#region

using System.Collections.Generic;
using AvoidClaws.Attributes;
using AvoidClaws.Buffs;
using AvoidClaws.Components;
using AvoidClaws.Data.State;
using AvoidClaws.Glue;
using AvoidClaws.Networking.Data;
using AvoidClaws.Stats;
using Godot;

#endregion

namespace AvoidClaws.Actors;

public interface IActor : IGameObject
{
    public Vector3 GlobalPosition { get; }
    public Vector3 GlobalRotation { get; }

    public bool IsDead { get; }
    bool ReconciliationMode { get; }

    public ActorAttributeSet Attributes { get; }
    public ActorStatSet Stats { get; }

    public void SetInputs(in ControllerInputs inputs);

    public T? GetComponent<T>() where T : IComponent;

    public void Destroy();

    public void SetClientFocused();

    public void ApplyBuff(IBuff buff, uint tick);
    public void RemoveBuff(IBuff buff, uint tick);
    public IEnumerable<IBuff> GetBuffs();
    public void TakeLethalDamage(IKableObject? source);

    public void TeleportTo(Vector3 position, Vector3? rotation = null);
    public void Respawn();
}