#region

using AvoidClaws.Services;
using Godot;

#endregion

namespace AvoidClaws.Glue;

public partial class GameGlue : Node
{
    [Inject]
    protected CoreGame Core { get; } = null!;

    protected bool IsClient => Core.Network.IsClient;
    protected bool IsServer => Core.Network.IsServer;
}