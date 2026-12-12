#region

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AvoidClaws.code.dotnet.Attributes;
using AvoidClaws.code.dotnet.Buffs;
using AvoidClaws.code.dotnet.Components;
using AvoidClaws.code.dotnet.Components.Core;
using AvoidClaws.code.dotnet.Data.State;
using AvoidClaws.code.dotnet.Extensions;
using AvoidClaws.code.dotnet.Glue.Managers;
using AvoidClaws.code.dotnet.Networking.Data;
using AvoidClaws.code.dotnet.Services;
using Godot;

#endregion

namespace AvoidClaws.code.dotnet.Actors;

public partial class LivingActor : CharacterBody3D, IActor
{
	[Signal]
	public delegate void RespawnTimerChangedEventHandler(float respawnTimerRemaining);

	[Inject]
	public CoreGame Core { get; } = null!;

#region EXPORTS

	[Export]
	protected Node3D ComponentContainer { get; private set; } = null!;

	[Export]
	protected Node3D BuffsContainer { get; private set; } = null!;

	[Export]
	private float _respawnTimeSeconds = 5f;

	private float _respawnTimer;

    [Export]
    protected Camera3D? FpvCamera { get; private set; } = null;

#endregion

#region VARIABLES

	private bool _isClientFocused;

	private Vector2 _moveInput = Vector2.Zero;
	private Vector2 _rotateInput = Vector2.Zero;
	private byte _attackInputsPacked;
	private byte _actionInputsPacked;

	private uint _lastInputReceivedTick;
	private uint _latestStateTickReceived;

	private ushort _ticksSinceStateSent;

	public bool IsDead => HealthComponent?.IsDead ?? false;
	public float TickDeltaTimeF => NetworkManager.TickDeltaTimeF;
	public bool Destroyed => IsQueuedForDeletion();

	private readonly ObjectState[] _stateHistory = new ObjectState[NetworkManager.MaxTickSequence];
	protected ControllerInputs Inputs;

	protected readonly Dictionary<KableId, IComponent> Components = new();
	protected readonly List<IBuff> AppliedBuffs = new();

	public ActorAttributeSet Attributes { get; } = new();

	public KableId KableId { get; private set; } = null!;

	public KableConnectionId AuthorityConnectionId { get; protected set; } = null!;
	public uint SpawnedOnTick { get; private set; }
    public bool IsRuntimeSpawned { get; set; } = false;
	public bool ReconciliationMode { get; private set; }
	public bool CoreProcessingEnabled { get; private set; }

	protected HealthComponent? HealthComponent;

	protected bool IsClient => Core.Network.IsClient;
	protected bool IsServer => Core.Network.IsServer;

	private StringBuilder _debugStringBuilder = new(100);

	private readonly ObjectState _stateCache = new();

	private readonly List<ObjectState> _reusableComponentStatesList = new();

	#endregion
	
	public void Spawned(uint spawnedTick)
	{
		SpawnedOnTick = spawnedTick;
	}
	
	public void KableSetup(KableId connectionId)
	{
		KableId = connectionId;
	}


	public virtual void Start(uint tick)
	{
		CoreProcessingEnabled = true;
		
		if(ComponentContainer == null)
        {
            throw new InvalidOperationException("ComponentContainer is null");
        }
		
		Components.Clear();
		foreach (var child in ComponentContainer.GetChildren())
		{
			if (child is IComponent component)
			{
				Components.Add(component.KableId, component);
			}
		}

		CacheComponentReferences();

		// Must all be attached before any component starts, so 'Start' sees final attribute values
		foreach (IComponent component in Components.Values)
		{
			Attributes.Attach(component);
		}

		foreach (IComponent component in Components.Values)
		{
			component.Start(tick);
		}

		foreach (IBuff buff in AppliedBuffs)
		{
			buff.Start(tick);
		}

        if (AuthorityConnectionId == Core.Network.MyConnectionId)
        {
            SetClientFocused();
        }
	}

	public virtual void Stop(uint tick)
	{
		CoreProcessingEnabled = false;
		
		foreach (IComponent component in Components.Values)
		{
			component.Stop(tick);
		}

		foreach (IBuff buff in AppliedBuffs)
		{
			buff.Stop(tick);
		}
	}

	public virtual void Teardown(uint tick)
	{
		foreach (IComponent component in Components.Values)
		{
			component.Teardown(tick);
		}

		foreach (IBuff buff in AppliedBuffs)
		{
			buff.Teardown(tick);
		}
	}

	protected virtual void CacheComponentReferences()
	{
		if (HealthComponent is not null)
		{
			HealthComponent.Died -= HandleDiedEvent;
			HealthComponent.HealthChanged -= HandleHealthChanged;
		}

		foreach (var component in Components.Values)
			switch (component)
			{
				case HealthComponent healthComponent:
					HealthComponent = healthComponent;
					break;
			}

		if (HealthComponent is not null)
		{
			HealthComponent.Died += HandleDiedEvent;
			HealthComponent.HealthChanged += HandleHealthChanged;
		}
	}

	public virtual void Respawn()
	{
		_respawnTimer = -1f;

		HealthComponent?.Revive();
		Velocity = Vector3.Zero;

		if (IsClient)
			return;

		Vector3 spawnPos = new(-20f + Core.Random.NextSingle() * 40, 10f, -20f + Core.Random.NextSingle() * 40f);
		// Vector3 spawnPos = new(0f, 15f, 0f);
		TeleportTo(spawnPos);
	}


	public void SetInputs(in ControllerInputs inputs)
	{
		Inputs = inputs;
	}
	public T? GetComponent<T>() where T : IComponent
	{
		return (T?)Components.Values.FirstOrDefault(x => x is T);
	}

	public void SetMovementInput(Vector2 input)
	{
		_moveInput = input;
	}

	public void SetRotationInput(Vector2 input)
	{
		_rotateInput = input;
	}

	public void SetAttackInputsPacked(byte input)
	{
		_attackInputsPacked = input;
	}

	public void SetActionInputsPacked(byte input)
	{
		_actionInputsPacked = input;
	}

	public virtual void SetClientFocused()
	{
		FpvCamera?.SetCurrent(true);
	}

	public virtual void ProcessInput(uint processingTick)
	{
		foreach (IComponent component in Components.Values)
		{
			component.ProcessInput(Inputs, processingTick);
		}
		
		ProcessInputCustom(processingTick);
	}

	public void SetKableAuthority(KableConnectionId connectionId)
	{
		AuthorityConnectionId = connectionId;
	}

	public virtual void HandleNetTick(uint tick)
	{
		if (Destroyed || !Core.Network.FinishedInitialSync)
			return;
		
		// if(OS.HasFeature("debug"))
		// 	EditorDescription = GetDebugString();
		
		// Backwards because buffs can remove themselves while ticking
		for (int i = AppliedBuffs.Count - 1; i >= 0; i--)
		{
			if (i < AppliedBuffs.Count)
				AppliedBuffs[i].HandleNetTick(tick);
		}

		foreach (IComponent component in Components.Values)
		{
			component.HandleNetTick(tick);
		}
        
		ProcessInput(tick);

		if (_respawnTimer > 0d && IsDead)
		{
			_respawnTimer -= TickDeltaTimeF;
			if (_respawnTimer <= 0f)
				Respawn();

			EmitSignalRespawnTimerChanged(_respawnTimer);
		}

		if (!IsDead)
		{
			MoveAndSlide();
		}

		RecordState(tick);
	}


	public void ApplyBuff(IBuff buff, uint tick)
	{
		if (AppliedBuffs.Contains(buff))
		{
			Core.LogDebug($"Attempted to apply same buff(${buff.KableId}) more than once to ActorId: ${KableId}");
			return;
		}

		if (buff is not Node node)
			return;

		if (buff.IsDirty || buff.ParentActor != null)
		{
			Core.LogDebug($"Attempted to apply buff({buff.KableId}) that was already used on another actor, or removed. ActorId: {KableId}");
			return;
		}

		// Buffs from 'GameWorld.SpawnPrefab' already have a parent
		if (node.GetParent() == null)
			BuffsContainer.AddChild(node);
		else
			node.Reparent(BuffsContainer, false);

		AppliedBuffs.Add(buff);
		buff.OnAttachedHandler(this, tick);
		Attributes.Attach(buff);
		buff.Start(tick);
		Core.World.Buffs.HandleBuffApplied(buff, tick);
	}

	public void RemoveBuff(IBuff buff, uint tick)
	{
		if (!AppliedBuffs.Remove(buff))
			return;

		Attributes.Detach(buff);
		buff.OnDetachedHandler(tick);
		buff.Stop(tick);
		Core.World.Buffs.HandleBuffRemoved(buff);

		if (buff is Node node)
		{
			BuffsContainer.RemoveChild(node);
			node.QueueFree();
		}
	}

	public IEnumerable<IBuff> GetBuffs()
	{
		return AppliedBuffs.AsEnumerable();
	}

	/// <summary>
	/// Stores the end-of-tick state. On clients this is the prediction that server states get compared to.
	/// </summary>
	private void RecordState(uint tick)
	{
		// Each slot needs its own instance, '_stateCache' is overwritten on every call
		ObjectState slot = _stateHistory[tick % NetworkManager.MaxTickSequence] ??= new ObjectState();
		WriteStateInto(slot, tick);
	}

	public ObjectState GetCurrentState(uint currentTick)
	{
		WriteStateInto(_stateCache, currentTick);
		return _stateCache;
	}

	private void WriteStateInto(ObjectState target, uint currentTick)
	{
		target.ResetCustoms();
		target.ObjectId = KableId;
		target.AuthorityConnectionId = AuthorityConnectionId;
		target.NetworkTick = currentTick;

		target.Put(Position);
		target.Put(Rotation);
		target.Put(Velocity);

		target.Put(Inputs.MoveInput);
		target.Put(Inputs.LookInput);
		target.Put(Inputs.AttackInputsPacked);
		target.Put(Inputs.ActionInputsPacked);

		GetCurrentStateCustom(target);
	}

	public IReadOnlyCollection<ObjectState> GetComponentStates(uint currentTick)
	{
		_reusableComponentStatesList.Clear();
		foreach (IComponent c in Components.Values)
		{
			_reusableComponentStatesList.Add(c.GetCurrentState(currentTick));
		}

		return _reusableComponentStatesList.AsReadOnly();
	}

	public void SetCurrentState(in ObjectState state)
	{
		state.ResetReadPositions();
		AuthorityConnectionId = state.AuthorityConnectionId;

		Position = state.ReadVector3();
		Rotation = state.ReadVector3();
		Velocity = state.ReadVector3();

		Inputs.MoveInput = state.ReadVector2();
		Inputs.LookInput = state.ReadVector2();
		Inputs.AttackInputsPacked = state.ReadByte();
		Inputs.ActionInputsPacked = state.ReadByte();

		SetCurrentStateCustom(state);
	}

	public void SetComponentStates(uint currentTick, in IReadOnlyCollection<ObjectState> states)
	{
		foreach (ObjectState componentState in states)
		{
			if (!Components.TryGetValue(componentState.ObjectId, out IComponent? targetComponent))
				continue;
			
			targetComponent.SetCurrentState(componentState);
		}
	}

	public void IngestNetworkState(in ObjectState state)
	{
		if (IsServer)
			throw new InvalidOperationException();

		_stateHistory[state.NetworkTick % NetworkManager.MaxTickSequence] = state;
	}

	public ObjectState GetHistoricState(uint targetTick)
	{
		return _stateHistory[targetTick % NetworkManager.MaxTickSequence];
	}

	public void RewindToTick(uint targetTick)
	{
		ObjectState? state = GetHistoricState(targetTick);
		if (state?.NetworkTick == targetTick)
			SetCurrentState(state);
	}

	public void ResetInputs()
	{
		_moveInput = Vector2.Zero;
		_rotateInput = Vector2.Zero;
		_attackInputsPacked = 0;
		_actionInputsPacked = 0;
	}


	public void TakeDamage(float amount, IKableObject? source)
	{
		HealthComponent?.TakeDamage(amount);
	}

	public void TakeHeal(float amount, IKableObject? source)
	{
		HealthComponent?.TakeHeal(amount);
	}

	public void Destroy(IKableObject? source)
	{
		HealthComponent?.TakeDamage(HealthComponent.CurrentHealth);
	}

	protected virtual void HandleDiedEvent()
	{
		_respawnTimer = _respawnTimeSeconds;

		if (IsServer)
			TeleportTo(new Vector3(0f, -100f, 0f));
	}

	public void Destroy()
	{
		if (Destroyed)
			return;

		QueueFree();
	}

	/// <summary>Max position difference (in meters) between a server state and our prediction before re-simulating</summary>
	public const float ReconciliationTolerance = 0.01f;

	public bool CheckNeedsNetReconciliation(ObjectState referenceState)
	{
		if (IsServer)
			return false;

		ObjectState? historicState = GetHistoricState(referenceState.NetworkTick);

		// We never predicted this tick, so there is nothing to trust over the server
		if (historicState?.NetworkTick != referenceState.NetworkTick)
			return true;

		// Small float/physics differences between the simulations aren't worth a full re-simulation
		return !Vector3.IsEqualApprox(referenceState.GetVector3AtIndex(0), historicState.GetVector3AtIndex(0), ReconciliationTolerance);
	}

	public virtual void LookAt(Vector3 target)
	{
		LookAt(target, Vector3.Zero);
	}

	public void TeleportTo(Vector3 position, Vector3? rotation = null)
	{
		GlobalPosition = position;
		if (rotation is not null)
			GlobalRotation = rotation.Value;
		
		ResetPhysicsInterpolation();
	}


	public void TryPlaySound(AudioStream? soundEffect, float pitch = 1.0f, bool interrupt = false)
	{
		if (ReconciliationMode)
			return;

		if (soundEffect is null)
			return;

		GetComponent<AudioPlayerComponent>()?.Play(soundEffect, pitch, interrupt);
	}

	public bool IsLogicAuthority()
	{
		return AuthorityConnectionId == Core.Network.MyConnectionId;
	}

    public string GetDebugString()
	{
		_debugStringBuilder.Clear();
		_debugStringBuilder.Append("[DEBUG]\n");
		_debugStringBuilder.Append($"KableId={KableId.Id}\n");
		_debugStringBuilder.Append($"AuthorityConnId={AuthorityConnectionId.Id}\n");
		_debugStringBuilder.Append("---\n");
		_debugStringBuilder.Append($"LookInput={Inputs.LookInput.ToString()}\n");
		_debugStringBuilder.Append($"MoveInput={Inputs.MoveInput.ToString()}\n");
		foreach (ActorAttribute attribute in Attributes.All)
			_debugStringBuilder.Append($"{attribute.Id}={attribute.Value} (base {attribute.BaseValue})\n");

		GetDebugStringCustom(ref _debugStringBuilder);

		return _debugStringBuilder.ToString();
	}

#region EMPTY VIRTUAL METHODS

	protected virtual void GetDebugStringCustom(ref StringBuilder stringBuilder) { }

	protected virtual void HandleHealthChanged(HealthComponent.HealthUpdateInfo healthUpdateInfo) { }
	protected virtual void GetCurrentStateCustom(in ObjectState stateBuffer) { }
	protected virtual void SetCurrentStateCustom(in ObjectState objectState) { }
	protected virtual void ProcessInputCustom(uint processingTick) { }

	#endregion
}
