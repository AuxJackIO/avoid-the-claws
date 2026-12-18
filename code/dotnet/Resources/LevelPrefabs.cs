#region

using Godot;

#endregion

namespace AvoidClaws.Resources;

public partial class LevelPrefabs : Node
{
    [Export]
    public PackedScene DevEnvMap { get; private set; } = null!;
}