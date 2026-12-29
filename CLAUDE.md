# Conventions

## Restrictions
- You are only permitted to edit files that are within/under the `tools/` and `code/dotnet/` folders. You may also edit files ending in `.DotSettings`, `.sln`, and `.csproj`. Make no changes to any other files.

## Code style
- Comments only allowed on class, function and method declarations: `/// <summary>` XML docs as needed, describing purpose/action.
- No comments of any kind (incl. XML docs and `//`) anywhere else: not inline, not on fields, 
properties, variables or attributes.
- Do not retroactively remove previously existing & commited inline comments in codeblocks.
- Do not remove previously existing or commited inline TODO comments(`// TODO:`).
- Do not add any TODO comments yourself into pre-existing code files.
- Be extremely concise when writing comments and sacrifice grammar for the sake of concision.
- Always use the most reasonable explicit type when defining a variable; and never use the 'var' keyword.

## Godot Engine (Godot)
- When writing code for a class that extends `Godot.Node`, avoid writing code into the class constructor/destructor. Most classes that extend `Godot.Node` will implement `ILifecycleObject`; use a relevant method from there instead when present. If it doesn't implement `ILifecycleObject`, override the `_Ready` function provided by `Godot.Node` instead.

## Dependency injection (DI)
- Get references to any class implementing `IService` (`CoreGame`, `EventBus`, etc.) via the `[Inject]` attribute; they will be filled at runtime by `DependencyManager`. For example: `[Inject] protected CoreGame Core { get; } = null!;`
- Never pass `IService` references through constructors or method parameters. 
- Scripts with 'Inject' annotated fields have those field references injected automatically when the node they're attached to enters the scene tree.
- For loggers, use message templates (`"Hit {ActorId}"`). Outside DI (static/pre-injection) use `GameLogger.CreateLogger<T>()`. Override log level with user arg `--log-level=Trace`. 
- Non-node objects with DI: Must call `DependencyManager.RegisterInjectable(obj)` after creating them (get `DependencyManager` itself via `[Inject]`). Fields marked for injection (`[Inject]`) are null until then.

## Headless network tests
- Run: `tools/run_net_tests.sh [-c clients] [test ...]` (`-l` lists, `-h` help). Logs in `.nettest-logs/<test>/`.
- Each test = 1 headless server + N headless client godot processes, coordinated via files in a shared sync dir.
- Adding a network test: Extend `code/dotnet/Testing/Tests/NetworkTest`, tag with `[NetworkTest("name", Clients = N)]`, override `RunServer`/`RunClient` (and `Setup` for custom join flows). Use `TestContext` for waits, barriers, shared values, asserts.
