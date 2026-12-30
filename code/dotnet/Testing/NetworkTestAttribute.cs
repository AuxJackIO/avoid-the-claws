#region

using System;

#endregion

namespace AvoidClaws.Testing;

/// <summary> Marks a <see cref="NetworkTest" /> for discovery by the headless <see cref="TestRunner" />. </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class NetworkTestAttribute(string name) : Attribute
{
    /// <summary> Unique id used on the command line </summary>
    public string Name { get; } = name;

    /// <summary> Client processes launched by default (the server is always launched as well) </summary>
    public int Clients { get; init; } = 1;

    /// <summary> Lowest client count this test accepts when overridden from the command line </summary>
    public int MinClients { get; init; } = 1;

    /// <summary> Whole-test timeout, per process </summary>
    public double TimeoutSeconds { get; init; } = 30;

    public string Description { get; init; } = "";
}