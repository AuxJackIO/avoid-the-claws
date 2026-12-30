using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AvoidClaws.Attributes;
using AvoidClaws.Buffs;
using AvoidClaws.Components;
using AvoidClaws.Components.Content;
using AvoidClaws.Data.State;
using AvoidClaws.Extensions;
using AvoidClaws.Glue;
using AvoidClaws.Glue.Managers;
using AvoidClaws.Networking.Data;
using AvoidClaws.Services;
using AvoidClaws.Stats;
using Godot;
using Godot.Collections;
using Microsoft.Extensions.Logging;

namespace AvoidClaws.Actors;

public partial class GameActor : GameObjectNode, IActor
{

	public event Action<Vector3, Quaternion>? TransformCorrected;

	[Inject]
	private ILogger<GameActor> Log { get; } = null!;

#region EXPORTS

	[Export]
	protected Node3D ComponentContainer { get; private set; } = null!;

	[Export]
	protected Node3D BuffsContainer { get; private set; } = null!;

    [Export]
    public Camera3D? FpvCamera { get; private set; }

    [Export]
    private Array<MeshInstance3D>? _meshesToHideInFPV;

    [Export]
    private Node3D? _meshRootToHideWhileDead;

#endregion

#region VARIABLES

	private bool _isClientFocused;

	private uint _lastInputReceivedTick;
	private uint _latestStateTickReceived;

	private ushort _ticksSinceStateSent;

	public bool IsDead => HealthComponent?.IsDead ?? false;

    private ControllerInputs _inputs;

    private readonly System.Collections.Generic.Dictionary<KableId, IComponent> _componentsByKableId = new();
	private readonly System.Collections.Generic.Dictionary<Type, IComponent> _componentsByType = new();
    private readonly List<IBuff> _appliedBuffs = new();

	public ActorAttributeSet Attributes { get; } = new();
	public ActorStatSet Stats => field ??= new ActorStatSet { AttributeSet = Attributes };

	public bool ReconciliationMode { get; private set; }

	protected HealthComponent? HealthComponent;

	private readonly List<ObjectState> _reusableComponentStatesList = new();

    /// <summary>
    /// Reference to this actor's CharacterBody (if any)
    /// </summary>
    public CharacterBody3D? CharacterBody { get; private set; }
    
    /// <summary>
    /// Reference to this actor's RigidBody (if any)
    /// </summary>
    public RigidBody3D? RigidBody { get; private set; }
    
    /// <summary>
    /// Exported reference to this actor's PhysicsBody (if any)
    /// </summary>
    [Export]
    public PhysicsBody3D? PhysicsBody { get; private set; }

    public new Vector3 GlobalPosition
    {
        get => base.GlobalPosition;
        set
        {
            if (PhysicsBody is null)
                base.GlobalPosition = value;
            else
                PhysicsBody.GlobalPosition = value;
        }
    }
    public new Vector3 GlobalRotation
    {
        get => base.GlobalRotation;
        set
        {
            if (PhysicsBody is null)
                base.GlobalRotation = value;
            else
                PhysicsBody.GlobalRotation = value;
        }
    }
    public new Transform3D GlobalTransform
    {
        get => base.GlobalTransform;
        set
        {
            if (PhysicsBody is null)
                base.GlobalTransform = value;
            else
                PhysicsBody.GlobalTransform = value;
        }
    }

    public Vector3 Velocity
    {
        get => CharacterBody?.Velocity ?? RigidBody?.LinearVelocity ?? Vector3.Zero;
        set
        {
            if (CharacterBody is not null)
                CharacterBody.Velocity = value;
            else if (RigidBody is not null)
                RigidBody.LinearVelocity = value;
        }
    }

    public Vector3 AngularVelocity
    {
        get => RigidBody?.AngularVelocity ?? Vector3.Zero;
        set => RigidBody?.AngularVelocity = value;
    }

    #endregion
	
	public override void Spawned(uint spawnedTick)
	{
		base.Spawned(spawnedTick);
        SetClientFocused(false);
    }
	
	public override void Start(uint tick)
	{
        switch (PhysicsBody)
        {
            case CharacterBody3D characterBody3D:
                CharacterBody = characterBody3D;
                break;
            case RigidBody3D rigidBody3D:
                RigidBody = rigidBody3D;
                break;
        }

        PhysicsBody?.TopLevel = true;
        
		base.Start(tick);
		
		if(ComponentContainer == null)
        {
            throw new InvalidOperationException("ComponentContainer is null");
        }
		
		_componentsByKableId.Clear();
        _componentsByType.Clear();
		foreach (var child in ComponentContainer.GetChildren())
		{
			if (child is IComponent component)
			{
				_componentsByKableId.Add(component.KableId, component);
                _componentsByType.Add(component.GetType(), component);
			}
		}

		CacheComponentReferences();

		// Must all be attached before any component starts, so 'Start' sees final attribute values
		foreach (IComponent component in _componentsByKableId.Values)
		{
			Attributes.Attach(component);
		}

		foreach (IComponent component in _componentsByKableId.Values)
		{
			Stats.Attach(component);
		}

		foreach (IComponent component in _componentsByKableId.Values)
		{
			component.Start(tick);
		}

		foreach (IBuff buff in _appliedBuffs)
		{
			buff.Start(tick);
		}

        HealthComponent?.Died += HandleDiedEvent;
        HealthComponent?.Revived += HandleRevivedEvent;
    }

    public override void Stop(uint tick)
	{
		base.Stop(tick);
		
		foreach (IComponent component in _componentsByKableId.Values)
		{
			component.Stop(tick);
		}

		foreach (IBuff buff in _appliedBuffs)
		{
			buff.Stop(tick);
		}
        
        HealthComponent?.Died -= HandleDiedEvent;
        HealthComponent?.Revived -= HandleRevivedEvent;
	}

	public override void Teardown(uint tick)
	{
		base.Teardown(tick);

		foreach (IComponent component in _componentsByKableId.Values)
		{
			component.Teardown(tick);
		}

		foreach (IBuff buff in _appliedBuffs)
		{
			buff.Teardown(tick);
		}
	}

    /// <summary>
    ///     Called every time this actor refreshes its list of applied <see cref="IComponent"/>
    /// </summary>
	protected virtual void CacheComponentReferences()
	{
        HealthComponent = GetComponent<HealthComponent>();
	}

    public virtual void Respawn()
	{
		Stats.FillAll();
		HealthComponent?.Revive();
        Velocity = Vector3.Zero;

		if (IsClient)
			return;

        // TODO: Add real respawn position calculation system; this is just a quick placeholder for now.
		Vector3 spawnPos = new(-20f + Core.Random.NextSingle() * 40, 10f, -20f + Core.Random.NextSingle() * 40f);
		TeleportTo(spawnPos);
	}


	public void ApplyControllerInputs(in ControllerInputs inputs)
	{
		_inputs = inputs;
	}
	public T? GetComponent<T>() where T : IComponent
	{
        if (_componentsByType.TryGetValue(typeof(T), out IComponent component))
        {
            return (T)component;
        }

        return default;
    }
    

	private void ProcessInput(uint processingTick)
	{
		foreach (IComponent component in _componentsByKableId.Values)
		{
			component.ProcessInput(_inputs, processingTick);
		}
		
		ProcessInputCustom(processingTick);
	}

	public override void HandleNetTick(uint tick)
	{
		if (Destroyed || !Core.Network.FinishedInitialSync)
			return;
        
		// if(OS.HasFeature("debug"))
		// 	EditorDescription = GetDebugString();
		
		// Backwards because buffs can remove themselves while ticking
		for (int i = _appliedBuffs.Count - 1; i >= 0; i--)
		{
			if (i < _appliedBuffs.Count)
				_appliedBuffs[i].HandleNetTick(tick);
		}

		foreach (IComponent component in _componentsByKableId.Values)
		{
			component.HandleNetTick(tick);
		}

		if (!IsDead)
			Stats.Tick(TickDeltaTimeF);
        
		ProcessInput(tick);

		if (!IsDead && PhysicsBody is not null)
		{
			MoveAndSlideFixed(NetworkManager.TickDeltaTime);
		}

        if(PhysicsBody is not null)
        {
            base.GlobalTransform = PhysicsBody.GlobalTransform;
        }
		RecordState(tick);
	}

	/// <summary>
	/// Syncs rigid bodies with physics after its step, re-records tick with the result.
	/// Replay reads physics directly, flushing would fire area/contact callbacks again.
	/// </summary>
	internal void HandlePhysicsStepped(uint tick, bool isReconciliation)
	{
		if (RigidBody is null || Destroyed || !Core.Network.FinishedInitialSync)
			return;

		if (isReconciliation)
		{
			Rid body = RigidBody.GetRid();
			RigidBody.GlobalTransform = PhysicsServer3D.BodyGetState(body, PhysicsServer3D.BodyState.Transform).AsTransform3D();
			RigidBody.LinearVelocity = PhysicsServer3D.BodyGetState(body, PhysicsServer3D.BodyState.LinearVelocity).AsVector3();
			RigidBody.AngularVelocity = PhysicsServer3D.BodyGetState(body, PhysicsServer3D.BodyState.AngularVelocity).AsVector3();
		}

		RigidBody.ForceUpdateTransform();
		base.GlobalTransform = RigidBody.GlobalTransform;
		RecordState(tick);
	}

	/// <summary>
	///     MoveAndSlide over a fixed delta. Godot uses the render frame delta outside physics frames (net ticks run in _Process),
	///     so velocity is scaled to cancel it out, then restored.
	/// </summary>
	private void MoveAndSlideFixed(double delta)
    {
        if (CharacterBody is null)
            return;
        
		double frameDelta = Engine.IsInPhysicsFrame() ? GetPhysicsProcessDeltaTime() : GetProcessDeltaTime();
		if (frameDelta <= 0d)
		{
            CharacterBody?.MoveAndSlide();
			return;
		}

		float scale = (float)(delta / frameDelta);
        Velocity *= scale;
        CharacterBody.MoveAndSlide();
        Velocity /= scale;
	}

    /// <summary>
    /// Aligns the global transform of this node to it's assigned PhysicsBody (if any)
    /// </summary>
    public void AlignWithPhysicsBody()
    {
        if (PhysicsBody is null)
            return;
        
        GlobalTransform = PhysicsBody.GlobalTransform;
    }


    public void ApplyBuff(IBuff buff)
    {
        ApplyBuff(buff, Core.Network.CurrentTick);
    }
	public void ApplyBuff(IBuff buff, uint tick)
	{
		if (_appliedBuffs.Contains(buff))
		{
			Log.LogDebug("Attempted to apply same buff({BuffId}) more than once to ActorId: {ActorId}", buff.KableId, KableId);
			return;
		}

		if (buff is not Node node)
			return;

		if (buff.IsDirty || buff.ParentActor != null)
		{
			Log.LogDebug("Attempted to apply buff({BuffId}) that was already used on another actor, or removed. ActorId: {ActorId}", buff.KableId, KableId);
			return;
		}

		// Buffs from 'GameWorld.SpawnPrefab' already have a parent
		if (node.GetParent() == null)
			BuffsContainer.AddChild(node);
		else
			node.Reparent(BuffsContainer, false);

		_appliedBuffs.Add(buff);
		buff.OnAttachedHandler(this, tick);
		Attributes.Attach(buff);
		Stats.Attach(buff);
		buff.Start(tick);
		Core.World.BuffManager.HandleBuffApplied(buff, tick);
	}

	public void RemoveBuff(IBuff buff, uint tick)
	{
		if (!_appliedBuffs.Remove(buff))
			return;

		Stats.Detach(buff);
		Attributes.Detach(buff);
		buff.OnDetachedHandler(tick);
		buff.Stop(tick);
		Core.World.BuffManager.HandleBuffRemoved(buff);

		if (buff is Node node)
		{
			BuffsContainer.RemoveChild(node);
			node.QueueFree();
		}
	}

	public IEnumerable<IBuff> GetBuffs()
	{
		return _appliedBuffs.AsEnumerable();
	}

	protected override void WriteCurrentStateIntoCustom(in ObjectState stateBuffer)
	{
		base.WriteCurrentStateIntoCustom(stateBuffer);

		stateBuffer.Put(GlobalPosition);
		stateBuffer.Put(GlobalRotation);
		stateBuffer.Put(Velocity);
        stateBuffer.Put(AngularVelocity);

		stateBuffer.PutInputs(_inputs);

		_statsUIntIndex = stateBuffer.UIntCount;
		_statsFloatIndex = stateBuffer.FloatCount;
		Stats.WriteState(stateBuffer);
	}

	public IReadOnlyCollection<ObjectState> GetComponentStates(uint currentTick)
	{
		_reusableComponentStatesList.Clear();
		foreach (IComponent c in _componentsByKableId.Values)
		{
			_reusableComponentStatesList.Add(c.GetCurrentState(currentTick));
		}

		return _reusableComponentStatesList.AsReadOnly();
	}

	protected override void SetCurrentStateCustom(in ObjectState objectState)
	{
		base.SetCurrentStateCustom(objectState);

        GlobalPosition = objectState.ReadVector3();
        GlobalRotation = objectState.ReadVector3();
        Velocity = objectState.ReadVector3();
        AngularVelocity = objectState.ReadVector3();
        RigidBody?.ForceUpdateTransform();
        if (PhysicsBody is not null)
            base.GlobalTransform = PhysicsBody.GlobalTransform;

		objectState.ReadInputsInto(ref _inputs);

		Stats.ReadState(objectState);
	}

	public void SetComponentStates(uint currentTick, in IReadOnlyCollection<ObjectState> states)
	{
		foreach (ObjectState componentState in states)
		{
			if (!_componentsByKableId.TryGetValue(componentState.ObjectId, out IComponent targetComponent))
				continue;
			
			targetComponent.SetCurrentState(componentState);
		}
	}

	/// <summary>
	/// Reports net reconciliation moved this actor. Offsets lead from corrected transform back to old one.
	/// </summary>
	internal void NotifyTransformCorrected(Vector3 positionOffset, Quaternion rotationOffset)
	{
		TransformCorrected?.Invoke(positionOffset, rotationOffset);
	}

	public void TakeDamage(float amount, IKableObject? source)
	{
		HealthComponent?.TakeDamage(amount);
	}

	public void TakeHeal(float amount, IKableObject? source)
	{
		HealthComponent?.TakeHeal(amount);
	}

	public void Kill(IKableObject? source = null)
	{
		HealthComponent?.TakeDamage(HealthComponent.CurrentHealth);
	}

    public virtual void SetClientFocused(bool value)
    {
        FpvCamera?.SetCurrent(value);
    
        if (_meshesToHideInFPV is not null && FpvCamera is not null)
        {
            foreach (MeshInstance3D mesh in _meshesToHideInFPV)
            {
                mesh.Visible = !value;
            }
        }
    }

	public void Destroy()
	{
		if (Destroyed)
			return;

		QueueFree();
	}

	/// <summary>Max position difference (in meters) between a server state and our prediction before re-simulating</summary>
	public const float ReconciliationTolerance = 0.1f;

    /// <summary>
    /// True if server state disagrees with our prediction. Only rigid bodies by default.
    /// </summary>
    public virtual bool CheckNeedsNetReconciliation(ObjectState referenceState)
    {
        if (IsServer || RigidBody is null)
            return false;

        ObjectState? historicState = GetHistoricState(referenceState.NetworkTick);
        if (historicState?.NetworkTick != referenceState.NetworkTick)
            return true;

        return !Vector3.IsEqualApprox(referenceState.PeekVector3AtIndex(0), historicState.PeekVector3AtIndex(0), ReconciliationTolerance);
    }

	/// <summary>Max stat difference between a server state and our prediction before re-simulating</summary>
	public const float StatReconciliationTolerance = 0.01f;

	private int _statsUIntIndex = -1;
	private int _statsFloatIndex = -1;

	/// <summary>
	///     True if the stats written by <see cref="WriteCurrentStateIntoCustom" /> differ between two states.
	///     Uses the uint/float offsets recorded on the last write, identical for every state this actor class writes.
	/// </summary>
	protected bool StatsDiffer(ObjectState a, ObjectState b, float tolerance)
	{
		if (_statsUIntIndex < 0 || _statsFloatIndex < 0)
			return false;

		uint count = a.PeekUIntAtIndex(_statsUIntIndex);
		if (count != b.PeekUIntAtIndex(_statsUIntIndex))
			return true;

		for (int i = 0; i < count; i++)
		{
			if (Math.Abs(a.PeekFloatAtIndex(_statsFloatIndex + i) - b.PeekFloatAtIndex(_statsFloatIndex + i)) > tolerance)
				return true;
		}

		return false;
	}

	public virtual void LookAt(Vector3 target)
	{
		LookAt(target, Vector3.Zero);
	}
    public void LookAt(Vector3 target, Vector3 up) => PhysicsBody?.LookAt(target, up);

	public void TeleportTo(Vector3 position, Vector3? rotation = null)
	{
		GlobalPosition = position;
		if (rotation is not null)
			GlobalRotation = rotation.Value;
		
		ResetPhysicsInterpolation();
	}


	public void PlaySound(AudioStream? soundEffect, float pitch = 1.0f, bool interrupt = false)
	{
		if (soundEffect is null)
			return;

		GetComponent<AudioPlayerComponent>()?.Play(soundEffect, pitch, interrupt);
	}

    private void HandleRevivedEvent()
    {
        _meshRootToHideWhileDead?.Visible = true;
    }

    private void HandleDiedEvent()
    {
        _meshRootToHideWhileDead?.Visible = false;
    }

	protected override void GetDebugStringCustom(ref StringBuilder stringBuilder)
	{
		base.GetDebugStringCustom(ref stringBuilder);
		stringBuilder.Append($"LookInput={_inputs.LookInput.ToString()}\n");
		stringBuilder.Append($"MoveInput={_inputs.MoveInput.ToString()}\n");
		foreach (ActorAttribute attribute in Attributes.All)
			stringBuilder.Append($"{attribute.Id}={attribute.Value} (base {attribute.BaseValue})\n");
		foreach (ActorStat stat in Stats.All)
			stringBuilder.Append($"{stat.Id}={stat.Current}/{stat.Max} ({stat.RatePerSecond}/s)\n");
	}

#region EMPTY VIRTUAL METHODS

	protected virtual void ProcessInputCustom(uint processingTick) { }

#endregion
}
