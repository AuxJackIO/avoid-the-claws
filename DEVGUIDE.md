### Major Notes:
- All C# Code is under `code/dotnet`
- Run network unit tests via `tools/run_net_tests.py`
- Any new features that aren't relevant to **all** GameActor should be instead implemented as a `Component`
- Try to follow existing architecture when writing new code.
- Always follow the standard "Call down, signal up" architecture on anything relating to the Godot scene tree(GodotNodes)
- Please review the Godot Engine doc on [C# Exported Properties](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_exports.html); AKA the `[Export]` attribute.
- Please review the Microsoft DotNet doc on [Nullable Reference Types](https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/null-safety/nullable-reference-types)

---

### Prefab Registry
Open the `core_game.tscn` scene(at the root of this project) in the Godot Editor.

In that scene there is a `GameResources` node. The children of that node
are how you can register prefabs for the game. Once you select the desired registry node, you'll be able to assign the prefabs in the right-hand 'Inspector' window. To add new prefab types/names, edit the corresponding
c# class for that registry. For example: `ActorPrefabs.cs` for the 
`ActorPrefabs` registry.
Currently, prefab registries are:
- ActorPrefabs
- BuffPrefabs
- ControllerPrefabs
- MapPrefabs

You can also register screen layers & game screen handles via the
`GameScreenLayers` and `GameScreenHandles` node.

---

## Code Style & Guidelines
#### General Styling
- Comments are only allowed on class, function and method declarations. Please use the `/// <summary>` (XML docs) style. Keep comments on variables
to a minimum.
- When writing code for a class that extends `Godot.Node`(The vast majority of non-static classes in this project), avoid writing code into the class constructor/destructor. Most classes that extend `Godot.Node` will implement `ILifecycleObject`; use a relevant method from there instead when present. If it doesn't implement `ILifecycleObject`, override the `_Ready` function provided by `Godot.Node` instead.
- If there is any chance a new variable you created will be null ever, it must be marked as a nullable type with a '?'. The only exception is `[Inject]` attributed variables.

####  Dependency injection (DI) / `[Inject]` Attribute
- Get references to any class implementing `IService` (`CoreGame`, `EventBus`, etc.) via the `[Inject]` attribute; they will be filled at runtime by `DependencyManager`. For example: `[Inject] protected CoreGame Core { get; } = null!;`
- Scripts with 'Inject' annotated fields have those field references injected automatically when the node they're attached to enters the scene tree. Fields marked for injection (`[Inject]`) are null until then.
