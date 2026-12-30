#region

using AvoidClaws.Services;
using Godot;

#endregion

namespace AvoidClaws.Glue.Managers;

public partial class LayerManager
    : Node,
      IService
{
    [Inject]
    protected CoreGame Core { get; } = null!;

    [Export]
    public CanvasLayer PauseLayer = null!;
}