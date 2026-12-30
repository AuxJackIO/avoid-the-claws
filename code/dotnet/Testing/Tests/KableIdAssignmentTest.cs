#region

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AvoidClaws.Glue;
using AvoidClaws.Networking.Data;
using Godot;

#endregion

namespace AvoidClaws.Testing.Tests;

/// <summary>
///     Every IGameObject in the game world must get a KableId, including ones placed in a map in the editor, which never pass through any SpawnPrefab() call. Each process checks its
///     own world, so the map loading path of both server and clients is covered.
/// </summary>
[NetworkTest("kable_id_assignment", Clients = 1, MinClients = 0, Description = "Every IGameObject in the world (incl. editor-placed map objects) has a unique KableId")]
public class KableIdAssignmentTest : NetworkTest
{
    private static readonly string[] PlacedNames                 = ["PlacedActor", "PlacedController", "PlacedBuff"];

    public override async Task RunServer(TestContext ctx) => await Run(ctx);

    public override async Task RunClient(TestContext ctx) => await Run(ctx);

    private async Task Run(TestContext ctx)
    {
        // Let queued objects start (actors/controllers get reparented on their first tick)
        await ctx.WaitTicks(3);

        // 1. The real map, as loaded by GameWorld.ChangeMapTo() on host/join
        List<IGameObject> mapObjects = Core.World.MapObjects.Values.ToList();
        ctx.Log($"Map contains {mapObjects.Count} editor-placed IGameObject(s): {string.Join(", ", mapObjects.Select(Describe))}");
        TestContext.Assert(mapObjects.Count > 0, "Loaded map has no IGameObjects, so editor-placed objects aren't covered (add one to the map or update this test)");
        AssertAllAssigned(ctx, "after map load");

        // Same map, same ids: pre-placed objects must be identifiable across server + clients
        await AssertMapObjectsMatchServer(ctx, "dev_map_objects");

        // 2. A scene shaped like an editor-made map (nested, instanced prefabs) added without any SpawnPrefab() call.
        // Mirrors what ChangeMapTo() does, minus the world reset that would drop the connected players.
        PackedScene? packedMap = BuildEditorLikeMap();
        Node mapInstance = packedMap.Instantiate();
        Core.World.LevelRoot.AddChild(mapInstance);

        // Includes the components inside the placed actor
        List<IGameObject>? placed = FindGameObjects(mapInstance);
        ctx.Log($"Editor-like test map contains {placed.Count} IGameObject(s)");
        List<IGameObject>? placedRoots = PlacedNames.Select(name => placed.OfType<Node>().FirstOrDefault(x => x.Name == name) as IGameObject).ToList();
        TestContext.Assert(placedRoots.All(x => x != null), $"Editor-like test map is missing one of: {string.Join(", ", PlacedNames)}");

        // Assigned synchronously when entering the tree, before any network tick could use them
        foreach (IGameObject? gameObject in placed)
        {
            TestContext.Assert(HasValidKableId(gameObject), $"{Describe(gameObject)} has no KableId right after being added to the tree");
        }

        Dictionary<IGameObject, KableId>? idsBefore = placed.ToDictionary(x => x, x => x.KableId);

        await ctx.WaitTicks(3);

        foreach (IGameObject? gameObject in placed)
        {
            TestContext.AssertEqual(idsBefore[gameObject], gameObject.KableId, $"{Describe(gameObject)} KableId after starting");
        }

        // Components aren't tracked by the world managers, the placed actor/controller/buff are
        foreach (IGameObject? gameObject in placedRoots)
        {
            TestContext.Assert(Core.World.GetGameObject(gameObject!.KableId) == gameObject, $"{Describe(gameObject)} isn't registered with the GameWorld under its KableId");
        }

        AssertAllAssigned(ctx, "after adding editor-like map");
    }

    /// <summary> Every IGameObject under GameWorld (and the level root) has a valid KableId, and no two share one </summary>
    private void AssertAllAssigned(TestContext ctx, string when)
    {
        List<IGameObject>? all = FindGameObjects(Core.World);
        // LevelRoot isn't guaranteed to live under GameWorld in the scene
        if (!Core.World.IsAncestorOf(Core.World.LevelRoot))
            all.AddRange(FindGameObjects(Core.World.LevelRoot));

        List<IGameObject>? missing = all.Where(x => !HasValidKableId(x)).ToList();
        TestContext.Assert(missing.Count == 0, $"{missing.Count} IGameObject(s) without a KableId {when}: {string.Join(", ", missing.Select(Describe))}");

        List<IGrouping<uint, IGameObject>>? duplicates = all.GroupBy(x => x.KableId.RawId).Where(g => g.Count() > 1).ToList();
        TestContext.Assert
            (
             duplicates.Count == 0,
             $"Duplicate KableIds {when}: {string.Join("; ", duplicates.Select(g => $"{g.Key} -> {string.Join(", ", g.Select(Describe))}"))}"
            );

        ctx.Log($"{all.Count} IGameObject(s) in world {when}, all with unique KableIds");
    }

    /// <summary> Packs a scene the way the editor saves one: nested plain nodes plus instanced prefabs, all owned by the scene root </summary>
    private PackedScene BuildEditorLikeMap()
    {
        Node3D? root = new Node3D { Name = "EditorPlacedTestMap" };
        Node3D? props = new Node3D { Name = "Props" };
        Node3D? deep = new Node3D { Name = "Deep" };
        root.AddChild(props);
        props.AddChild(deep);

        AddInstance(root, deep, Core.Resources.GetPrefabByPath(TestPrefabResources.PlayerActorPrefabResourcePath), "PlacedActor");
        AddInstance(root, root, Core.Resources.GetPrefabByPath(TestPrefabResources.BlankControllerPrefabResourcePath), "PlacedController");
        AddInstance(root, props, Core.Resources.GetPrefabByPath(TestPrefabResources.SpeedBuffPrefabResourcePath), "PlacedBuff");

        props.Owner = root;
        deep.Owner = root;

        PackedScene? packed = new PackedScene();
        Error error = packed.Pack(root);
        root.Free();
        TestContext.AssertEqual(Error.Ok, error, "packing editor-like test map");
        return packed;
    }

    private static void AddInstance(Node owner, Node parent, PackedScene? prefab, string name)
    {
        TestContext.Assert(prefab != null, $"Prefab for '{name}' is not set");
        Node instance = prefab!.Instantiate(PackedScene.GenEditState.Instance);
        instance.Name = name;
        parent.AddChild(instance);
        instance.Owner = owner;
    }

    private static List<IGameObject> FindGameObjects(Node root)
    {
        List<IGameObject> result = new List<IGameObject>();
        Collect(root, result);
        return result;

        static void Collect(Node node, List<IGameObject> result)
        {
            if (node is IGameObject gameObject)
                result.Add(gameObject);
            foreach (Node child in node.GetChildren(true))
            {
                Collect(child, result);
            }
        }
    }

    private static bool HasValidKableId(IGameObject gameObject) => gameObject.KableId.IsValid;

    private static string Describe(IGameObject gameObject)
    {
        string path = gameObject is Node node && node.IsInsideTree() ? node.GetPath() : "?";
        return $"{gameObject.GetType().Name}({path})";
    }
}