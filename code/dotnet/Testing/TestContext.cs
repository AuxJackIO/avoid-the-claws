using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AvoidClaws.code.dotnet.Networking.Data;
using AvoidClaws.code.dotnet.Services;
using Godot;

namespace AvoidClaws.code.dotnet.Testing;

public sealed class TestFailedException(string message) : Exception(message);

/// <summary>
///     Per-process view of a running <see cref="NetworkTest" />.
///     Processes coordinate through files in a sync directory shared by every role of the test.
/// </summary>
public sealed class TestContext
{
    public const string ServerRole = "server";
    private const string FailedPrefix = "__failed.";

    [Inject]
    private CoreGame Core { get; } = null!;

    private readonly Node _frameSource;
    private readonly TestErrorLogger _errorLogger;
    private readonly string _syncDir;
    private readonly Stopwatch _elapsed = Stopwatch.StartNew();

    public string TestName { get; }
    public int ClientCount { get; }

    /// <summary>-1 on the server</summary>
    public int ClientIndex { get; }

    public double TimeoutSeconds { get; }
    public string HostAddress { get; init; } = "127.0.0.1";

    /// <summary>Fail as soon as <see cref="CoreGame.DisplayErrorMessage" /> fires in this process</summary>
    public bool FailOnCriticalError { get; set; } = true;

    /// <summary>Fail as soon as any error (e.g. an unhandled exception) is logged in this process, reporting its stack trace</summary>
    public bool FailOnLoggedError { get; set; } = true;

    public bool IsServer => ClientIndex < 0;
    public string RoleName => RoleOf(ClientIndex);
    public IEnumerable<string> AllRoles => Enumerable.Range(0, ClientCount).Select(RoleOf).Prepend(ServerRole);

    public TestContext(Node frameSource, TestErrorLogger errorLogger, string testName, int clientIndex, int clientCount, string syncDir, double timeoutSeconds)
    {
        _frameSource = frameSource;
        _errorLogger = errorLogger;
        TestName = testName;
        ClientIndex = clientIndex;
        ClientCount = clientCount;
        _syncDir = syncDir;
        TimeoutSeconds = timeoutSeconds;
        Directory.CreateDirectory(_syncDir);
    }

    public static string RoleOf(int clientIndex) => clientIndex < 0 ? ServerRole : $"client{clientIndex}";

#region LOGGING / ASSERTS

    public void Log(string message) => GD.Print($"[TEST:{RoleName}] {message}");

    public static void Fail(string message) => throw new TestFailedException(message);

    public static void Assert(bool condition, string message)
    {
        if (!condition)
            Fail(message);
    }

    public static void AssertEqual<T>(T expected, T actual, string what)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            Fail($"{what}: expected '{expected}', got '{actual}'");
    }

    public static void AssertNear(Vector3 expected, Vector3 actual, float tolerance, string what)
    {
        float distance = expected.DistanceTo(actual);
        if (distance > tolerance)
            Fail($"{what}: expected {expected}, got {actual} (distance {distance:0.###} > {tolerance})");
    }

#endregion

#region WAITING

    /// <summary>Throws if the test timed out, a peer process failed, or a critical error was raised</summary>
    public void CheckAbort()
    {
        if (_elapsed.Elapsed.TotalSeconds > TimeoutSeconds)
            Fail($"Test timed out after {TimeoutSeconds}s");

        if (FailOnCriticalError && Core.DisplayedErrorMessages.Count > 0)
            Fail($"Critical error raised: {Core.DisplayedErrorMessages[0].Message}");

        if (FailOnLoggedError && _errorLogger.FirstError is { } error)
            Fail($"Error logged: {error}");

        foreach (string role in AllRoles)
        {
            if (role != RoleName && File.Exists(SyncPath(FailedPrefix + role)))
                Fail($"Peer '{role}' failed");
        }
    }

    public async Task NextFrame()
    {
        await _frameSource.ToSignal(_frameSource.GetTree(), SceneTree.SignalName.ProcessFrame);
        CheckAbort();
    }

    public async Task WaitSeconds(double seconds)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < seconds)
            await NextFrame();
    }

    /// <summary>Waits until the network tick advanced by the given amount</summary>
    public async Task WaitTicks(uint ticks)
    {
        uint target = Core.Network.CurrentTick + ticks;
        while (Core.Network.CurrentTick < target)
            await NextFrame();
    }

    public async Task WaitUntil(Func<bool> condition, string description, double timeoutSeconds = 10)
    {
        var sw = Stopwatch.StartNew();
        while (!condition())
        {
            if (sw.Elapsed.TotalSeconds > timeoutSeconds)
                Fail($"Timed out after {timeoutSeconds}s waiting for: {description}");
            await NextFrame();
        }
    }

    /// <summary>
    ///     Waits until a position stays still (within <paramref name="epsilon" /> per tick) for <paramref name="stableTicks" /> ticks in a row,
    ///     e.g. an actor that finished falling/walking and whose replicated state settled
    /// </summary>
    public async Task WaitUntilAtRest(Func<Vector3> position, string description, uint stableTicks = 20, float epsilon = 0.001f, double timeoutSeconds = 10)
    {
        var sw = Stopwatch.StartNew();
        Vector3 last = position();
        uint stable = 0;
        while (stable < stableTicks)
        {
            if (sw.Elapsed.TotalSeconds > timeoutSeconds)
                Fail($"Timed out after {timeoutSeconds}s waiting for {description} to come to rest (last at {last})");

            await WaitTicks(1);
            Vector3 current = position();
            stable = current.DistanceTo(last) <= epsilon ? stable + 1 : 0;
            last = current;
        }
    }

#endregion

#region CROSS-PROCESS SYNC

    /// <summary>Blocks until every role (server + all clients) reached the barrier with this name</summary>
    public async Task Barrier(string name, double timeoutSeconds = 15)
    {
        WriteSyncFile($"barrier.{name}.{RoleName}", "");
        await WaitUntil(() => AllRoles.All(role => File.Exists(SyncPath($"barrier.{name}.{role}"))), $"barrier '{name}'", timeoutSeconds);
    }

    /// <summary>Publishes a value other roles can read with <see cref="WaitForShared" /></summary>
    public void Share(string key, string value) => WriteSyncFile($"shared.{key}.{RoleName}", value);

    public void Share(string key, Vector3 value) => Share(key, FormattableString.Invariant($"{value.X},{value.Y},{value.Z}"));

    public async Task<string> WaitForShared(string key, string role, double timeoutSeconds = 15)
    {
        string path = SyncPath($"shared.{key}.{role}");
        await WaitUntil(() => File.Exists(path), $"shared value '{key}' from '{role}'", timeoutSeconds);
        return await File.ReadAllTextAsync(path);
    }

    public async Task<Vector3> WaitForSharedVector3(string key, string role, double timeoutSeconds = 15)
    {
        string[] parts = (await WaitForShared(key, role, timeoutSeconds)).Split(',');
        return new Vector3
        (
            float.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture),
            float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture),
            float.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture)
        );
    }

    public async Task<KableConnectionId> GetClientConnectionId(int clientIndex)
    {
        return new KableConnectionId(uint.Parse(await WaitForShared("__connid", RoleOf(clientIndex))));
    }

    internal void MarkFailed(string message) => WriteSyncFile(FailedPrefix + RoleName, message);

    private string SyncPath(string fileName) => Path.Combine(_syncDir, fileName);

    private void WriteSyncFile(string fileName, string content)
    {
        // Write + rename, so readers never see a half written file
        string path = SyncPath(fileName);
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, content);
        File.Move(tmp, path, true);
    }

#endregion

#region CONNECTION HELPERS

    /// <summary>Server only: hosts and waits until every client connected</summary>
    /// <param name="mapPath">Map resource to host, defaults to the dev map. Clients load it via the join MapSyncPacket.</param>
    public async Task HostAndWaitForClients(int? expectedClients = null, string? mapPath = null)
    {
        Assert(IsServer, "HostAndWaitForClients is server only");
        PackedScene? map = null;
        if (mapPath != null)
        {
            map = GD.Load<PackedScene>(mapPath);
            Assert(map != null, $"Failed to load map '{mapPath}'");
        }

        Core.Network.HostServer(map);
        Assert(Core.Network.IsServer, "Failed to host server");
        WriteSyncFile("__server_ready", "");
        Log($"Hosting on port {Core.Network.ServerPort}");

        int expected = expectedClients ?? ClientCount;
        await WaitUntil(() => Core.Network.ConnectedPeersCount >= expected, $"{expected} client(s) to connect", 20);
    }

    /// <summary>Client only: connects once the server is listening and waits for the initial sync</summary>
    public async Task JoinServer()
    {
        Assert(!IsServer, "JoinServer is client only");
        await WaitUntil(() => File.Exists(SyncPath("__server_ready")), "server to start hosting", 20);

        Core.Network.ConnectToHost(HostAddress);
        await WaitUntil(() => Core.Network.MyConnectionId.IsValid && Core.Network.FinishedInitialSync, "connection + initial sync", 20);

        Share("__connid", Core.Network.MyConnectionId.Id.ToString());
        Log($"Joined as connection {Core.Network.MyConnectionId}");
    }

#endregion
}
