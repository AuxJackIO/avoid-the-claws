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

/// <summary> API for <see cref="GameActor" /> </summary>
public interface IActor : IGameObject
{
    Vector3 GlobalPosition { get; }
    Vector3 GlobalRotation { get; }

    /// <summary> If this actor has a <see cref="HealthComponent" />, check if it is dead. Otherwise, always false. </summary>
    bool IsDead { get; }

    /// <summary> Attributes registered to this actor </summary>
    ActorAttributeSet Attributes { get; }

    /// <summary> Stats registered to this actor </summary>
    ActorStatSet Stats { get; }

    /// <summary> Sets the inputs of this actor to the provided ControllerInputs </summary>
    void ApplyControllerInputs(in ControllerInputs inputs);

    /// <summary> Gets the component that matches the provided generic type 'T'. Returns null if none are found. </summary>
    T? GetComponent<T>() where T : IComponent;

    /// <summary> Applies a buff to this actor. Buff must be already spawned into the scene. </summary>
    void ApplyBuff(IBuff buff, uint tick);

    /// <summary> Removes the provided buff instance from this actor. </summary>
    void RemoveBuff(IBuff buff, uint tick);

    /// <summary> List of all buffs currently applied to this actor </summary>
    IEnumerable<IBuff> GetBuffs();

    /// <summary> If this actor has a <see cref="HealthComponent" />, take lethal damage. </summary>
    void Kill(IKableObject? source = null);

    /// <summary> Teleport this actor to the provided position. </summary>
    void TeleportTo(Vector3 position, Vector3? rotation = null, bool resetVelocity = true);
}