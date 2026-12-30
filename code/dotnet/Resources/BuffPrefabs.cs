#region

using Godot;

#endregion

namespace AvoidClaws.Resources;

/// <summary> Acts as a way to reference GameActor prefabs in the Godot Editor that can be used throughout the entire game. </summary>
public partial class BuffPrefabs : Node
{
    [Export]
    public PackedScene? SpeedBuffPrefab { get; private set; }
}