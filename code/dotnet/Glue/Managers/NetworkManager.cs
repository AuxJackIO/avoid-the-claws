#region

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using AvoidClaws.Actors;
using AvoidClaws.Data.State;
using AvoidClaws.Events.Networking;
using AvoidClaws.Extensions;
using AvoidClaws.Networking.Data;
using AvoidClaws.Networking.Packets;
using AvoidClaws.Networking.Packets.State;
using AvoidClaws.Services;
using Godot;
using LiteNetLib;
using LiteNetLib.Utils;
using Microsoft.Extensions.Logging;

#endregion

namespace AvoidClaws.Glue.Managers;

public partial class NetworkManager : Node, IService
{
	public const uint NetworkTicksPerSecond = 60;
	private const double MaxSlewAdjust = 0.1d;
	private const int MaxSlewableTickCount = 10;
	public const uint MaxTickSequence = 512;
	private const int DesiredTicksBuffer = 3;
    private const int MaxNetTicksPerFrame = 7;
    private const int TicksBetweenServerNetworkStatePacket = 3;

	public static double TickDeltaTime => 1d / NetworkTicksPerSecond;
	public static float TickDeltaTimeF => 1f / NetworkTicksPerSecond;

	private readonly NetDataWriter _cachedNetWriter = new();
	private readonly Dictionary<KableConnectionId, KableConnection> _kablePeers = new();

	private readonly List<KableConnectionId> _toSkipPeersCache = new();
	private readonly Dictionary<GameActor, Transform3D> _transformsBeforeReconciliation = new();

	private NetworkState? _lastReceivedNetworkState;
	private long _lastStateReceivedTimestamp;
	private bool _hasSyncedClock;

	private EventBasedNetListener? _listener;
	private NetManager? _netManager;

	public int ServerPort { get; set; } = 5225;
	private NetworkState? _cachedNetworkState;

	public bool FinishedInitialSync => IsServer || (_lastReceivedNetworkState?.FinishedInitialSync ?? false);

	[Inject]
	protected CoreGame Core { get; } = null!;

	[Inject]
	protected DependencyManager Dependencies { get; } = null!;

	[Inject]
	private ILogger<NetworkManager> Log { get; } = null!;

	public KableConnectionId MyConnectionId { get; internal set; }

	public PacketHandlersManager PacketHandlersManager { get; protected set; } = null!;


	public bool IsClient => !IsServer;
	public bool IsServer { get; private set; }

	public int ConnectedPeersCount => _netManager?.ConnectedPeersCount ?? 0;
	public uint CurrentTick => _networkTick;

	/// <summary>Client only: how often a server state disagreed with our prediction and forced a re-simulation</summary>
	public int ReconciliationCount { get; private set; }
	public int ClockResetCount { get; private set; }


    private byte _netTickRolloverCounter = 0;
	private uint _networkTick = 0;
	private double _networkTimeScaler = 1d;
    private long _lastFrameSystemTimestamp = Stopwatch.GetTimestamp();

    /// <summary>Scaled seconds not yet consumed by net ticks. Carried over between frames so no time is lost.</summary>
    private double _tickTimeAccumulator;
    private int _broadcastNetworkStateCooldownTicks = 0;

	private readonly NetworkInitPacket _networkInitPacketReusable = new();
	private readonly NetworkStatePacket _networkStatePacketReusable = new();
	private readonly NetPlayerJoinedEvent _netPlayerJoinedEventReusable = new();

    private int _netTicksThisFrameCounter = 0;
    
	public override void _Ready()
	{
		base._Ready();

        Engine.PhysicsTicksPerSecond = (int)NetworkTicksPerSecond;

		_listener = new EventBasedNetListener();
		_netManager = new NetManager(_listener)
		{
			AutoRecycle = true,
			IPv6Enabled = false,
			MaxConnectAttempts = 10
		};

		PacketHandlersManager = new PacketHandlersManager();
		Dependencies.RegisterInjectable(PacketHandlersManager);
		PacketHandlersManager.DiscoverPacketHandlers(Assembly.GetExecutingAssembly());

		_listener.PeerConnectedEvent += HandlePeerConnected;
		_listener.PeerDisconnectedEvent += HandlePeerDisconnected;
		_listener.NetworkErrorEvent += HandleNetworkError;
		_listener.NetworkReceiveEvent += HandleNetworkReceive;
		_listener.ConnectionRequestEvent += HandleNetworkConnectionRequested;
		_listener.NetworkLatencyUpdateEvent += HandleNetworkLatencyUpdate;
	}


	public override void _ExitTree()
	{
		base._ExitTree();

		_listener?.PeerConnectedEvent -= HandlePeerConnected;
		_listener?.PeerDisconnectedEvent -= HandlePeerDisconnected;
		_listener?.NetworkErrorEvent -= HandleNetworkError;
		_listener?.NetworkReceiveEvent -= HandleNetworkReceive;
		_listener?.ConnectionRequestEvent -= HandleNetworkConnectionRequested;
		_listener?.NetworkLatencyUpdateEvent -= HandleNetworkLatencyUpdate;
	}

	protected void Reset()
	{
		_netManager?.DisconnectAll();
		_netManager?.Stop();
		_kablePeers.Clear();
		_lastReceivedNetworkState = null;
		_hasSyncedClock = false;
		_cachedNetworkState = null;
		_networkTick = 0;
        _netTickRolloverCounter = 0;
		IsServer = false;
		MyConnectionId = KableConnectionId.Empty;
	}

	public void DisconnectNetwork(string reason = "Unknown fatal connection error.")
	{
        Log.LogWarning("Disconnected from network: {Reason}", reason);
        
        Reset();
        Core.DisplayedErrorMessages.Clear();

        Core.World.ResetWorld();
        Core.Screens.DisplayMainMenuScreen();

        Core.DisplayErrorMessage(reason);
	}

    private NetworkState _networkStateReusable = new();
	public NetworkState GetCurrentState()
	{
        _networkStateReusable.Reset();
        _networkStateReusable.NetworkTick = _networkTick;
        _networkStateReusable.FinishedInitialSync = true;
        
        foreach (IGameObject gameObject in Core.World.GameObjectsIncludingQueued)
        {
            // ReSharper disable once PossibleNullReferenceException
            _networkStateReusable.ObjectStates.Add(gameObject.GetCurrentState(_networkTick));
        }

		if (IsServer)
            _networkStateReusable.ServerKableId = MyConnectionId;

		GetStateCustom(ref _networkStateReusable);
		return _networkStateReusable;
	}

	protected virtual void GetStateCustom(ref NetworkState state)
	{
	}

	public NetworkState GetStateOrCached()
	{
		if (_cachedNetworkState.HasValue && _cachedNetworkState.Value.NetworkTick == _networkTick)
			return _cachedNetworkState.Value;

		_cachedNetworkState = GetCurrentState();
		return _cachedNetworkState.Value;
	}

	public void IngestNetworkState(NetworkState state)
	{
		// States arrive unreliably + out of order, an older one would rewind us backwards
		if (_lastReceivedNetworkState.HasValue && state.NetworkTick <= _lastReceivedNetworkState.Value.NetworkTick)
			return;

        if (_lastReceivedNetworkState is null && Core.Screens.Handles.LoadingScreenHandle.Visible)
        {
            Core.Screens.HideAll();
        }

		bool needsReconciliation = false;
        if(state.ObjectStates?.Count > 0)
        {
            foreach (ObjectState objectState in state.ObjectStates)
            {
                IGameObject? gameObject = Core.World.GetGameObject(objectState.ObjectId);
                if (gameObject is not GameActor gameActor)
                    continue;
                if (gameActor.CheckNeedsNetReconciliation(objectState))
                {
                    needsReconciliation = true;
                    break;
                }
            }

            foreach (ObjectState objectState in state.ObjectStates)
            {
                IGameObject? tmpKableObject = Core.World.GetGameObject(objectState.ObjectId);

                tmpKableObject?.IngestNetworkState(objectState);
            }
        }

		// After ingesting, so that rewinding lands on the server's state instead of our own misprediction
		if (needsReconciliation)
		{
			ProcessNetReconciliation(state);
		}

		_lastReceivedNetworkState = state;
		_lastStateReceivedTimestamp = Stopwatch.GetTimestamp();
	}

	private void ProcessNetReconciliation(NetworkState state)
	{
		ReconciliationCount++;
		uint referenceTick = state.NetworkTick;
		// States are captured at the end of their tick, so the reference tick itself is already simulated
        uint processingTick = referenceTick + 1;

		_transformsBeforeReconciliation.Clear();
		foreach (GameActor actor in Core.World.Actors.SpawnedActors.OfType<GameActor>())
		{
			if (actor.CharacterBody is not null || actor.RigidBody is not null)
				_transformsBeforeReconciliation[actor] = actor.GlobalTransform;
		}

		foreach (IGameObject gameObject in Core.World.GameObjects)
		{
			gameObject.RewindToTick(referenceTick);
		}

		while (processingTick <= _networkTick)
		{
			Core.World.ProcessNetTick(processingTick, true);

			processingTick++;
		}

		foreach ((GameActor actor, Transform3D oldTransform) in _transformsBeforeReconciliation)
		{
			if (!IsInstanceValid(actor) || !actor.IsInsideTree())
				continue;

			Vector3 positionOffset = oldTransform.Origin - actor.GlobalPosition;
			Quaternion rotationOffset = Quaternion.Identity;
			if (actor.RigidBody is not null)
				rotationOffset = oldTransform.Basis.GetRotationQuaternion() * actor.GlobalTransform.Basis.GetRotationQuaternion().Inverse();

			if (!positionOffset.IsZeroApprox() || !rotationOffset.IsEqualApprox(Quaternion.Identity))
				actor.NotifyTransformCorrected(positionOffset, rotationOffset.Normalized());
		}
		_transformsBeforeReconciliation.Clear();
	}

	protected virtual void SetStateCustom(ref NetworkState state)
	{
	}

	private void HandleNetworkReceive(NetPeer peer, NetPacketReader reader, byte channel, DeliveryMethod deliveryMethod)
	{
		KableConnection senderConnection = peer.GetKableConnection();
		if (senderConnection is null)
			return;

		PacketHandlersManager.ProcessRawPacket(reader, _networkTick, senderConnection);
	}

	private void HandleNetworkConnectionRequested(ConnectionRequest request)
	{
		if (!IsServer)
		{
			request.Reject();
			return;
		}

		Log.LogInformation("Net connection requested");
		request.Accept();
	}

	private void HandleNetworkError(IPEndPoint endPoint, SocketError socketError)
	{
		if (IsServer)
			return;

        DisconnectNetwork($"NetworkManager: Fatal System.Net error: {socketError.ToString()}");
	}

	private void HandlePeerDisconnected(NetPeer peer, DisconnectInfo disconnectInfo)
	{
		if (IsClient)
		{
            DisconnectNetwork($"Lost connection to the server.\nDisconnectReason: {disconnectInfo.Reason}");
			return;
		}

		KableConnection? foundConnection = peer.GetKableConnection();
		if (foundConnection is null)
			return;

		_kablePeers.Remove(foundConnection.ConnectionId);

		foreach (IGameObject gameObject in Core.World.GetAllOwnedBy(foundConnection))
			Core.World.DestroyObject(gameObject.KableId);
	}

	private void HandleNetworkLatencyUpdate(NetPeer peer, int latency)
	{
        KableConnection connection = peer.GetKableConnection();
		connection?.LastLatency = latency;
	}

	private void HandlePeerConnected(NetPeer peer)
	{
		Log.LogInformation("New net peer connected");
        KableConnection connection = new KableConnection(peer, Core.GenerateUniqueKableId());
		peer.SetKableConnection(connection);

		if (IsServer)
		{
			_kablePeers.Add(connection.ConnectionId, connection);
			_networkInitPacketReusable.AssignedConnectionId = connection.ConnectionId;
			_networkInitPacketReusable.ServerConnectionId = GetServerConnectionId();
			SendToClientReliableOrdered(_networkInitPacketReusable, connection);
		}

		_netPlayerJoinedEventReusable.JoinedNetTick = _networkTick;
		_netPlayerJoinedEventReusable.KableConnectionId = connection.ConnectionId;
		
		Core.EventBus.Publish(_netPlayerJoinedEventReusable);
	}

	public override void _Process(double delta)
	{
		base._Process(delta);

		_netManager?.PollEvents();

		CalculateNetTimeScaler();

        long now = Stopwatch.GetTimestamp();
        double addVal = Stopwatch.GetElapsedTime(_lastFrameSystemTimestamp, now).TotalSeconds * _networkTimeScaler;
        _tickTimeAccumulator += addVal;
        _lastFrameSystemTimestamp = now;

        _netTicksThisFrameCounter = 0;
		while (_tickTimeAccumulator >= TickDeltaTime && _netTicksThisFrameCounter < MaxNetTicksPerFrame)
        {
            _tickTimeAccumulator -= TickDeltaTime;
			_networkTick++;
            if (_networkTick == 0)
                _netTickRolloverCounter++;
			Core.ProcessNetTick(_networkTick);
			if (IsServer)
            {
                if(_broadcastNetworkStateCooldownTicks < 1)
                {
                    BroadcastNetworkState();
                    _broadcastNetworkStateCooldownTicks = TicksBetweenServerNetworkStatePacket;
                }
                else
                {
                    _broadcastNetworkStateCooldownTicks--;
                }
            }
            _netTicksThisFrameCounter++;
		}

        // Hit the per-frame cap (e.g. after a long stall): drop the backlog instead of spiraling.
        // Clients get pulled back in line by the clock sync.
        if (_netTicksThisFrameCounter >= MaxNetTicksPerFrame)
            _tickTimeAccumulator = Math.Min(_tickTimeAccumulator, TickDeltaTime);
    }

	/// <summary>
	///     Server only: sends the authoritative state of this tick to every client
	/// </summary>
	private void BroadcastNetworkState()
	{
		if (_kablePeers.Count == 0)
			return;

		_networkStatePacketReusable.State = GetStateOrCached();
		_cachedNetWriter.Reset();
		PacketHandlersManager.SerializePacket(_cachedNetWriter, _networkStatePacketReusable);

		foreach (KableConnection connection in _kablePeers.Values)
		{
			// Unreliable packets can't be fragmented, oversized states fall back to reliable delivery
            DeliveryMethod deliveryMethod = _cachedNetWriter.Length <= connection.NetPeer.GetMaxSinglePacketSize(DeliveryMethod.Unreliable)
				? DeliveryMethod.Unreliable
				: DeliveryMethod.ReliableUnordered;
			connection.SendPacket(_cachedNetWriter, deliveryMethod);
		}
	}

	private void CalculateNetTimeScaler()
	{
		_networkTimeScaler = 1d;

		if (IsServer)
			return;
		if (!_lastReceivedNetworkState.HasValue)
			return;

		uint estimatedServerTick = EstimateServerTick(_lastReceivedNetworkState.Value.NetworkTick);
        // Signed, a client behind the server would otherwise wrap around to a huge offset
		long currentOffset = (long)_networkTick - estimatedServerTick;

		int desiredOffset = GetDesiredTickLead();
		int offsetError = (int)Math.Clamp(currentOffset - desiredOffset, int.MinValue, int.MaxValue);

		double adjustment = Math.Clamp(offsetError * 0.01d, -MaxSlewAdjust, MaxSlewAdjust);
		_networkTimeScaler = 1.0d - adjustment;

		// First state after connecting always snaps, our clock starts at 0
		if (!_hasSyncedClock || Math.Abs(offsetError) > MaxSlewableTickCount)
		{
			if (_hasSyncedClock)
			{
				ClockResetCount++;
				Log.LogWarning("Clock desync of {OffsetError} ticks detected. Hard resetting clock", offsetError);
			}
			_hasSyncedClock = true;
			_networkTimeScaler = 1d;
            _netTickRolloverCounter = _lastReceivedNetworkState.Value.TickRolloverCounter;
			_networkTick = estimatedServerTick + (uint)desiredOffset;
        }
	}

	/// <summary>
	///     Newest received state tick, advanced by time since receipt. States only arrive every few ticks.
	/// </summary>
	private uint EstimateServerTick(uint lastStateTick)
	{
		double secondsSinceState = Stopwatch.GetElapsedTime(_lastStateReceivedTimestamp).TotalSeconds;
		return lastStateTick + (uint)(secondsSinceState * NetworkTicksPerSecond);
	}

	/// <summary>
	///     How far the client runs ahead of the newest server state. The received state is already half a round trip old,
	///     and our inputs need another half to reach the server, so a full round trip plus a safety buffer
	///     lets inputs for tick X arrive before the server simulates tick X.
	/// </summary>
	private int GetDesiredTickLead()
	{
		// LiteNetLib reports latency as half the round trip time, in ms
		int latencyMs = _kablePeers.Values.FirstOrDefault()?.LastLatency ?? 0;
		int roundTripTicks = (int)Math.Ceiling(latencyMs * 2 / 1000d * NetworkTicksPerSecond);
		return DesiredTicksBuffer + roundTripTicks;
	}

	public void ConnectToHost(string hostAddress)
	{
		if (_netManager == null)
		{
			Log.LogError("NetworkManager not initialized");
			GetTree().Quit();
			return;
		}

		Reset();
		_netManager?.Start();
		_netManager?.Connect(hostAddress, ServerPort, "ships_prototype");
		Log.LogInformation("Connecting to host {Host}:{Port}", hostAddress, ServerPort);
	}

	/// <param name="map">Map to host, defaults to the dev map</param>
	public void HostServer(PackedScene? map = null)
	{
		if (_netManager is null || _netManager.IsRunning)
		{
			Log.LogError("Tried to start server more than once");
			return;
		}

		Reset();

		IsServer = true;
		_netManager.Start(ServerPort);

		Core.World.ChangeMapTo(map ?? Core.Resources.LevelPrefabs.DevEnvMap);
		MyConnectionId = KableConnectionId.Server;

		Core.Resources.LoadingScreenHandle.Visible = false;

		_netPlayerJoinedEventReusable.JoinedNetTick = _networkTick;
		_netPlayerJoinedEventReusable.KableConnectionId = MyConnectionId;
		Core.EventBus.Publish(_netPlayerJoinedEventReusable);
	}


	public KableConnectionId GetServerConnectionId()
	{
		if (IsServer)
			return MyConnectionId;

		// Objects can spawn on clients before the first state packet arrives
		return _lastReceivedNetworkState?.ServerKableId ?? KableConnectionId.Server;
	}

	public KableConnection? GetKableConnectionFromId(KableConnectionId kableId)
	{
		return _kablePeers.Values.FirstOrDefault(kablePeer => kablePeer.ConnectionId == kableId);
	}

	internal IReadOnlyDictionary<KableConnectionId, KableConnection> GetKablePeersReference()
	{
		return _kablePeers;
	}

	internal void RegisterKableConnection(KableConnection kableConnection)
	{
		_kablePeers.TryAdd(kableConnection.ConnectionId, kableConnection);
	}

	private void SendToClient<T>(T packet, KableConnection client, DeliveryMethod deliveryMethod) where T : IGamePacket
	{
		_cachedNetWriter.Reset();
		PacketHandlersManager.SerializePacket(_cachedNetWriter, packet);
		client.SendPacket(_cachedNetWriter, deliveryMethod);
	}

	public void SendToClientUnreliable<T>(T packet, KableConnection client) where T : IGamePacket
	{
		SendToClient<T>(packet, client, DeliveryMethod.Unreliable);
	}

	public void SendToClientReliableOrdered<T>(T packet, KableConnection client) where T : IGamePacket
	{
		SendToClient<T>(packet, client, DeliveryMethod.ReliableOrdered);
	}

	public void SendToClientReliableUnordered<T>(T packet, KableConnection client) where T : IGamePacket
	{
		SendToClient<T>(packet, client, DeliveryMethod.ReliableUnordered);
	}

	private void SendToAllConnected<T>(T packet, DeliveryMethod deliveryMethod, params KableConnectionId[]? connectionsToSkip) where T : IGamePacket
	{
		_toSkipPeersCache.Clear();

		if (connectionsToSkip?.Length > 0)
			_toSkipPeersCache.AddRange(connectionsToSkip);

		_cachedNetWriter.Reset();
		PacketHandlersManager.SerializePacket(_cachedNetWriter, packet);

		_kablePeers
			.Where(pair => !_toSkipPeersCache.Contains(pair.Key))
			.ToList()
			.ForEach(x => x.Value.SendPacket(_cachedNetWriter, deliveryMethod));
	}

	public void SendToAllUnreliable<T>(T packet, params KableConnectionId[]? connectionsToSkip) where T : IGamePacket
	{
		SendToAllConnected<T>(packet, DeliveryMethod.Unreliable, connectionsToSkip);
	}

	public void SendToAllReliableOrdered<T>(T packet, params KableConnectionId[]? connectionsToSkip) where T : IGamePacket
	{
		SendToAllConnected<T>(packet, DeliveryMethod.ReliableOrdered, connectionsToSkip);
	}

	public void SendToAllReliableUnordered<T>(T packet, params KableConnectionId[]? connectionsToSkip) where T : IGamePacket
	{
		SendToAllConnected<T>(packet, DeliveryMethod.ReliableUnordered, connectionsToSkip);
	}
}
