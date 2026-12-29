#region

using System.Collections.Generic;
using AvoidClaws.Attributes;
using AvoidClaws.Buffs;
using AvoidClaws.Components;
using AvoidClaws.Components.Content;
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

    /// <summary>
    ///     If this actor has a <see cref="HealthComponent"/>, check if it is dead. Otherwise, always false.
    /// </summary>
    public bool IsDead { get; }

    /// <summary>
    ///     Attributes registered to this actor
    /// </summary>
    public ActorAttributeSet Attributes { get; }
    
    /// <summary>
    ///     Stats registered to this actor
    /// </summary>
    public ActorStatSet Stats { get; }

    /// <summary>
    ///     Sets the inputs of this actor to the provided ControllerInputs
    /// </summary>
    public void ApplyControllerInputs(in ControllerInputs inputs);

    /// <summary>
    ///     Gets the component that matches the provided generic type 'T'. Returns null if none are found.
    /// </summary>
    public T? GetComponent<T>() where T : IComponent;

    /// <summary>
    ///     Applies a buff to this actor. Buff must be already spawned into the scene.
    /// </summary>
    public void ApplyBuff(IBuff buff, uint tick);
    /// <summary>
    ///     Removes the provided buff instance from this actor.
    /// </summary>
    public void RemoveBuff(IBuff buff, uint tick);
    /// <summary>
    ///     List of all buffs currently applied to this actor
    /// </summary>
    public IEnumerable<IBuff> GetBuffs();
    /// <summary>
    ///     If this actor has a <see cref="HealthComponent"/>, take lethal damage.
    /// </summary>
    public void Kill(IKableObject? source = null);

    /// <summary>
    ///     Teleport this actor to the provided position.
    /// </summary>
    public void TeleportTo(Vector3 position, Vector3? rotation = null);
    
    /// <summary>
    ///     Respawns this actor
    /// </summary>
    public void Respawn();
}