#region

using System.Collections.Concurrent;
using System.Linq;
using Godot;
using Godot.Collections;

#endregion

namespace AvoidClaws.Testing;

/// <summary>
///     Captures every error Godot logs (incl. unhandled C# exceptions in engine callbacks and ILogger errors), with its stack trace, so a test can fail on it immediately
/// </summary>
public sealed partial class TestErrorLogger : Logger
{
    private readonly ConcurrentQueue<string> _errors = new ConcurrentQueue<string>();

    public bool HasErrors => !_errors.IsEmpty;

    /// <summary> First captured error, null if none </summary>
    public string? FirstError => _errors.TryPeek(out string? error) ? error : null;

    /// <summary> Records errors with message + stack (.NET trace if present, else Godot script backtraces) </summary>
    public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Array<ScriptBacktrace> scriptBacktraces)
    {
        if (errorType is not ((int)ErrorType.Error or (int)ErrorType.Script))
            return;

        string message = string.IsNullOrEmpty(rationale) ? code : rationale;
        string text    = $"{message}\n   at: {function} ({file}:{line})";
        if (!message.Contains("\n   at "))
        {
            string backtraces = string.Join("\n", scriptBacktraces.Where(x => !x.IsEmpty()).Select(x => x.Format()));
            if (backtraces.Length > 0)
                text += "\n" + backtraces;
        }

        _errors.Enqueue(text);
    }
}