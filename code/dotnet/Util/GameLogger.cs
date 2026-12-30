#region

using System;
using System.Runtime.Loader;
using AvoidClaws.Util.Logging;
using Godot;
using Microsoft.Extensions.Logging;

#endregion

namespace AvoidClaws.Util;

/// <summary>
///     Owns the global <see cref="ILoggerFactory" />. Prefer using <c> [Inject] ILogger&lt;T&gt; </c>; use <see cref="CreateLogger{T}" /> only where injection isn't available. Min
///     level: Debug in debug builds, Information otherwise; override with user arg <c> --log-level=Trace </c>.
/// </summary>
public static class GameLogger
{
    private static ILoggerFactory? _factory;

    public static ILoggerFactory Factory => _factory ??= CreateFactory();

    public static ILogger<T> CreateLogger<T>() => Factory.CreateLogger<T>();

    public static ILogger CreateLogger(Type type) => Factory.CreateLogger(type);

    private static ILoggerFactory CreateFactory()
    {
        ILoggerFactory? factory = LoggerFactory.Create
            (builder => builder
                       .AddProvider(new GodotLoggerProvider())
                       .SetMinimumLevel(ResolveMinimumLevel())
            );

        // Release the factory when Godot unloads the assembly (editor C# rebuild), so the unload attempt isn't blocked
        AssemblyLoadContext? loadContext = AssemblyLoadContext.GetLoadContext(typeof(GameLogger).Assembly);
        if (loadContext != null)
        {
            loadContext.Unloading += _ =>
                                     {
                                         _factory?.Dispose();
                                         _factory = null;
                                     };
        }

        return factory;
    }

    private static LogLevel ResolveMinimumLevel()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            const string prefix = "--log-level=";
            if (arg.StartsWith(prefix, StringComparison.Ordinal)
             && Enum.TryParse(arg[prefix.Length..], true, out LogLevel level))
                return level;
        }

        return OS.HasFeature("debug") ? LogLevel.Debug : LogLevel.Information;
    }
}