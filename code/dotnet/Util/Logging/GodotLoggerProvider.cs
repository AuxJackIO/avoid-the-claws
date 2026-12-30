#region

using System;
using System.Collections.Concurrent;
using Godot;
using Microsoft.Extensions.Logging;
using Environment = System.Environment;

#endregion

namespace AvoidClaws.Util.Logging;

/// <summary> Routes <see cref="ILogger" /> output into Godot (Output panel, Debugger, user://logs/godot.log, stdout) </summary>
public sealed class GodotLoggerProvider : ILoggerProvider
{
    private readonly ConcurrentDictionary<string, GodotLogger> _loggers = new ConcurrentDictionary<string, GodotLogger>();

    public ILogger CreateLogger(string categoryName)
    {
        return _loggers.GetOrAdd(categoryName, name => new GodotLogger(name));
    }

    public void Dispose()
    {
        _loggers.Clear();
    }
}

public sealed class GodotLogger : ILogger
{
    private readonly string _shortCategory;

    public GodotLogger(string categoryName)
    {
        // Strip namespace and generic arity for readability
        int    lastDot   = categoryName.LastIndexOf('.');
        string shortName = lastDot >= 0 ? categoryName[(lastDot + 1)..] : categoryName;
        int    tick      = shortName.IndexOf('`');
        _shortCategory = tick >= 0 ? shortName[..tick] : shortName;
    }

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;

    public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel))
            return;

        string message = $"[{DateTime.Now:HH:mm:ss.fff}] [{LevelTag(logLevel)}] [{_shortCategory}] {formatter(state, exception)}";
        if (exception != null)
            message += Environment.NewLine + exception;

        switch (logLevel)
        {
            case LogLevel.Warning:
                GD.PushWarning(message);
                break;
            case LogLevel.Error:
            case LogLevel.Critical:
                GD.PushError(message);
                break;
            default:
                GD.Print(message);
                break;
        }
    }

    private static string LevelTag(LogLevel level)
    {
        return level switch
               {
                   LogLevel.Trace       => "TRC",
                   LogLevel.Debug       => "DBG",
                   LogLevel.Information => "INF",
                   LogLevel.Warning     => "WRN",
                   LogLevel.Error       => "ERR",
                   LogLevel.Critical    => "CRT",
                   _                    => "???",
               };
    }

    private sealed class NullScope : IDisposable
    {
        public static readonly NullScope Instance = new NullScope();

        public void Dispose() { }
    }
}