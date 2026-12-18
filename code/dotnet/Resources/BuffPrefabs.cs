using Godot;

namespace AvoidClaws.Resources;

public partial class BuffPrefabs : Node
{
    [Export]
    public PackedScene? SpeedBuffPrefab { get; private set; }
}