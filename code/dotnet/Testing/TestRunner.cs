#region

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using AvoidClaws.Services;
using Godot;

#endregion

namespace AvoidClaws.Testing;

/// <summary>
///     Headless network test entry point. Driven by user args after '--' on the godot command line:
///     <code>
///     --list-tests
///     --test=NAME --role=server|client --client-index=I --clients=N --port=P --sync-dir=DIR
///     </code>
///     Usually launched through tools/run_net_tests.py, which starts the server + all clients for each test.
/// </summary>
public partial class TestRunner : Node
{
    [Inject]
    private CoreGame Core { get; } = null!;

    [Inject]
    private DependencyManager Dependencies { get; } = null!;

    private static Dictionary<string, string>? _args;

    private readonly TestErrorLogger _errorLogger = new TestErrorLogger();

    private static Dictionary<string, string> Args => _args ??= ParseArgs(OS.GetCmdlineUserArgs());

    public static bool IsTestMode => Args.ContainsKey("test") || Args.ContainsKey("list-tests");

    public override void _Ready()
    {
        base._Ready();
        // Deferred so every other node finished its _Ready first
        Callable.From(() => { _ = RunAsync(); }).CallDeferred();
    }

    private async Task RunAsync()
    {
        if (Args.ContainsKey("list-tests"))
        {
            foreach ((Type? type, NetworkTestAttribute? attr) in DiscoverTests())
            {
                GD.Print($"NETTEST|{attr.Name}|{attr.Clients}|{attr.MinClients}|{attr.TimeoutSeconds.ToString(CultureInfo.InvariantCulture)}|{attr.Description}");
            }

            GetTree().Quit(0);
            return;
        }

        TestContext? ctx = null;
        try
        {
            string name = Args["test"];
            (Type? testType, NetworkTestAttribute? attr) = DiscoverTests().FirstOrDefault(x => x.Attr.Name == name);
            if (testType == null)
                throw new TestFailedException($"Unknown test '{name}'");

            bool isServer    = GetArg("role", "server") == "server";
            int  clients     = int.Parse(GetArg("clients", attr.Clients.ToString()));
            int  clientIndex = isServer ? -1 : int.Parse(GetArg("client-index", "0"));
            if (clients < attr.MinClients)
                throw new TestFailedException($"Test needs at least {attr.MinClients} client(s), got {clients}");

            Core.Network.ServerPort = int.Parse(GetArg("port", Core.Network.ServerPort.ToString()));

            OS.AddLogger(_errorLogger);

            ctx = new TestContext
                  (
                   this,
                   _errorLogger,
                   name,
                   clientIndex,
                   clients,
                   GetArg("sync-dir", OS.GetUserDataDir() + "/nettest_sync"),
                   double.Parse(GetArg("timeout", attr.TimeoutSeconds.ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture)
                  ) { HostAddress = GetArg("host", "127.0.0.1") };
            Dependencies.RegisterInjectable(ctx);

            NetworkTest? test = (NetworkTest)Activator.CreateInstance(testType)!;
            Dependencies.RegisterInjectable(test);

            ctx.Log($"Starting '{name}' ({clients} client(s))");
            await test.Setup(ctx);
            if (ctx.IsServer)
                await test.RunServer(ctx);
            else
                await test.RunClient(ctx);

            // Keep every process alive until all are done, so nobody sees an unexpected disconnect mid-test
            await ctx.Barrier("__done");

            ctx.Log("PASS");
            GetTree().Quit(0);
        }
        catch (Exception e)
        {
            string message = e is TestFailedException ? e.Message : e.ToString();
            ctx?.MarkFailed(message);
            GD.PrintErr($"[TEST:{ctx?.RoleName ?? "?"}] FAIL: {message}");
            GetTree().Quit(1);
        }
    }

    private static string GetArg(string key, string fallback) => Args.TryGetValue(key, out string? value) ? value : fallback;

    private static List<(Type Type, NetworkTestAttribute Attr)> DiscoverTests()
    {
        return Assembly
              .GetExecutingAssembly()
              .GetTypes()
              .Where(t => !t.IsAbstract && typeof(NetworkTest).IsAssignableFrom(t))
              .Select(t => (Type: t, Attr: t.GetCustomAttribute<NetworkTestAttribute>()!))
              .Where(x => x.Attr != null)
              .OrderBy(x => x.Attr.Name)
              .ToList();
    }

    private static Dictionary<string, string> ParseArgs(string[] args)
    {
        Dictionary<string, string> result = new Dictionary<string, string>();
        foreach (string arg in args)
        {
            if (!arg.StartsWith("--"))
                continue;
            int eq = arg.IndexOf('=');
            if (eq < 0)
                result[arg[2..]] = "";
            else
                result[arg[2..eq]] = arg[(eq + 1)..];
        }

        return result;
    }
}