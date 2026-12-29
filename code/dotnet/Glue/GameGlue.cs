#region

using AvoidClaws.Services;
using Godot;

#endregion

namespace AvoidClaws.Glue;

/// <summary>
///     Represents any specific & unique global code that is needed to "glue" the core architecture together for this specific game
/// </summary>
public partial class GameGlue : Node
{
    [Inject]
    protected CoreGame Core { get; } = null!;

    protected bool IsClient => Core.Network.IsClient;
    protected bool IsServer => Core.Network.IsServer;
}