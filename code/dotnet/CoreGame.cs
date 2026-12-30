#region

using System;
using System.Collections.Generic;
using AvoidClaws.Data;
using AvoidClaws.Events;
using AvoidClaws.Glue.Managers;
using AvoidClaws.Networking.Data;
using AvoidClaws.Resources;
using AvoidClaws.Screens;
using AvoidClaws.Services;
using AvoidClaws.Testing;
using AvoidClaws.World;
using Godot;
using Microsoft.Extensions.Logging;

#endregion

namespace AvoidClaws;

/// <summary> Represents the entire 'custom' game framework as a whole, and provides direct references to many core game APIs </summary>
public partial class CoreGame
    : Node,
      IService
{
#region INJECTIONS

    [Inject]
    public EventBus EventBus { get; private set; } = null!;

    [Inject]
    public NetworkManager Network { get; private set; } = null!;

    [Inject]
    public GameResources Resources { get; private set; } = null!;

    [Inject]
    public GameWorld World { get; private set; } = null!;

    [Inject]
    public GameScreens Screens { get; private set; } = null!;

    [Inject]
    private ILogger<CoreGame> Log { get; set; } = null!;

#endregion

    [Export]
    private Label? _fpsCounterLabel;

    public Random Random { get; } = new Random(Guid.NewGuid().GetHashCode());

    public bool IsClient => !IsServer;
    public bool IsServer => Network.IsServer;

    public readonly List<ErrorMessage> DisplayedErrorMessages = new List<ErrorMessage>();

    private Rid _rootWorld3DSpaceRid;

    public override void _Ready()
    {
        _rootWorld3DSpaceRid = GetViewport().World3D.Space;
        PhysicsServer3D.SpaceSetActive(_rootWorld3DSpaceRid, false);

        if (TestRunner.IsTestMode)
        {
            AddChild(new TestRunner { Name = nameof(TestRunner) });
            return;
        }

        Screens.DisplayMainMenuScreen();
    }

    public void DisplayErrorMessage(string message, float timeoutSeconds = 30f)
    {
        DisplayedErrorMessages.Add(new ErrorMessage { Message = message, SecondsRemaining = timeoutSeconds });
    }

    /// <summary> Generate a random KableId that isn't currently already in use. </summary>
    public KableId GenerateUniqueKableId()
    {
        uint tmp = GenerateRawKableId();
        while (World.DoesKableIdExist(tmp))
        {
            tmp = GenerateRawKableId();
        }

        return new KableId(tmp);
    }

    /// <summary> Generate a random uint representing a kableId. 0 is reserved for 'unknown' 1 is reserved for 'server' </summary>
    private uint GenerateRawKableId()
    {
        uint result = 0;
        while (result < 2)
        {
            result = (uint)Random.Next() + (uint)Random.Next();
        }

        return result;
    }

    internal void ProcessNetTick(uint tick)
    {
        for (int i = 0; i < DisplayedErrorMessages.Count; i++)
        {
            DisplayedErrorMessages[i].SecondsRemaining -= NetworkManager.TickDeltaTimeF;
            if (DisplayedErrorMessages[i].SecondsRemaining <= 0)
                DisplayedErrorMessages.RemoveAt(i);
        }

        if (DisplayedErrorMessages.Count > 1)
            DisplayedErrorMessages.Sort((a, b) => a.SecondsRemaining.CompareTo(b.SecondsRemaining));

        World.ProcessNetTick(tick);
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        _fpsCounterLabel?.Text = "FPS: " + Math.Round(Engine.GetFramesPerSecond(), 1);
    }

    /// <summary> Steps forward one physics frame using RapierPhysics </summary>
    public void StepPhysics3D(double delta)
    {
        PhysicsServer3D.Singleton.Call("space_step", _rootWorld3DSpaceRid, delta);
    }

    /// <summary> Flush all current RapierPhysicsServer data into Godot physics nodes </summary>
    public void FlushPhysics3D()
    {
        PhysicsServer3D.Singleton.Call("space_flush_queries", _rootWorld3DSpaceRid);
    }
}