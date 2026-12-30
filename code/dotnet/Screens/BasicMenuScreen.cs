#region

using AvoidClaws.Services;
using Godot;
using Microsoft.Extensions.Logging;

#endregion

namespace AvoidClaws.Screens;

public abstract partial class BasicMenuScreen : Control
{
    [Inject]
    public CoreGame Core { get; private set; } = null!;

    [Inject]
    protected ILogger Log { get; private set; } = null!;

    public override void _Ready()
    {
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }
}