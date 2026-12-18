#region

using Godot;

#endregion

namespace AvoidClaws.Resources;

public partial class ActorPrefabs : Node
{
    [Export]
    public PackedScene? PlayerActorPrefab { get; private set; }
}