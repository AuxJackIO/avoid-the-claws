#region

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using AvoidClaws.code.dotnet.Actors;
using AvoidClaws.code.dotnet.Buffs;
using AvoidClaws.code.dotnet.Controllers;
using AvoidClaws.code.dotnet.Extensions;
using AvoidClaws.code.dotnet.Glue;
using AvoidClaws.code.dotnet.Networking.Data;
using AvoidClaws.code.dotnet.Services;
using AvoidClaws.code.dotnet.Util.Exceptions;
using Godot;
using Microsoft.Extensions.Logging;

#endregion

namespace AvoidClaws.code.dotnet.Resources;

public partial class GameResources : Node, IService
{
    [Inject]
    protected CoreGame Core { get; } = null!;

    [Inject]
    private ILogger<GameResources> Log { get; } = null!;
    
    [Export]
    public Control LoadingScreenHandle { get; private set; } = null!;
    
    [Export]
    public ActorPrefabs ActorPrefabs { get; private set; } = null!;

    [Export]
    public BuffPrefabs BuffPrefabs { get; private set; } = null!;

    [Export]
    public ControllerPrefabs ControllerPrefabs { get; private set; } = null!;
    
    [Export]
    public LevelPrefabs LevelPrefabs { get; private set; } = null!;
    
    private const string PrefabsFolderResourcePath = "res://prefabs/";

    private readonly List<Tuple<Type, PackedScene>> _actorRegistry = new();
    private readonly List<Tuple<Type, PackedScene>> _controllerRegistry = new();
    private readonly List<Tuple<Type, PackedScene>> _buffRegistry = new();

    private List<string> _relevantPrefabsFound = new();

    [SuppressMessage("ReSharper", "ConstantNullCoalescingCondition")]
    public override void _Ready()
    {
        ActorPrefabs ??= (ActorPrefabs)FindChild("ActorPrefabs");
        ControllerPrefabs ??= (ControllerPrefabs)FindChild("ControllerPrefabs");
        LevelPrefabs ??= (LevelPrefabs)FindChild("LevelPrefabs");
        BuffPrefabs ??= (BuffPrefabs)FindChild("BuffPrefabs");
        
        _relevantPrefabsFound.Clear();
        FindRelevantPrefabPathsInDirectory(PrefabsFolderResourcePath);
        _relevantPrefabsFound.Sort(StringComparer.CurrentCultureIgnoreCase);
        RegisterFoundRelevantPrefabs();
        
        Log.LogDebug("Detected: {ActorCount} Actors, {BuffCount} Buffs, {ControllerCount} Controllers", _actorRegistry.Count, _buffRegistry.Count, _controllerRegistry.Count);
    }
    private void FindRelevantPrefabPathsInDirectory(in string rootResourcePath)
    {
        // To be absolutely sure that the list of actors, buffs, etc. is in the exact same order on all clients
        // I am making an alphabetically ordered list of full resource paths and then doing actual processing on each path in alphabetical order.
        string[] files = ResourceLoader.ListDirectory(rootResourcePath);
        foreach (string fileName in files)
        {
            string fullPath = rootResourcePath.PathJoin(fileName);
            if (fileName.EndsWith('/'))
            {
                FindRelevantPrefabPathsInDirectory(fullPath);
                continue;
            }
            if (!ResourceLoader.Exists(fullPath))
                continue;
            
            PackedScene? packedScene;
            try
            {
                packedScene = ResourceLoader.Load<PackedScene>(fullPath);
            }
            catch (InvalidCastException ex)
            {
                continue;
            }

            if (packedScene == null)
                continue;

            Type? rootNodeScript = packedScene.GetRootNodeType();
            bool isRelevant = typeof(IActor).IsAssignableFrom(rootNodeScript) ||
                              typeof(IBuff).IsAssignableFrom(rootNodeScript) ||
                              typeof(IController).IsAssignableFrom(rootNodeScript);
            if (isRelevant)
            {
                _relevantPrefabsFound.Add(fullPath);
            }
        }
    }

    private void RegisterFoundRelevantPrefabs()
    {
        _actorRegistry.Clear();
        _buffRegistry.Clear();
        _controllerRegistry.Clear();
        
        foreach (string filePath in _relevantPrefabsFound)
        {
            if (!ResourceLoader.Exists(filePath))
                continue;
            
            PackedScene? packedScene;
            try
            {
                packedScene = ResourceLoader.Load<PackedScene>(filePath);
            }
            catch (InvalidCastException ex)
            {
                continue;
            }

            if (packedScene == null)
                continue;

            Type? rootNodeScript = packedScene.GetRootNodeType();
            
            if (typeof(IActor).IsAssignableFrom(rootNodeScript))
            {
                _actorRegistry.Add(new Tuple<Type, PackedScene>(rootNodeScript, packedScene));
            }
            else if (typeof(IBuff).IsAssignableFrom(rootNodeScript))
            {
                _buffRegistry.Add(new Tuple<Type, PackedScene>(rootNodeScript, packedScene));
            }
            else if (typeof(IController).IsAssignableFrom(rootNodeScript))
            {
                _controllerRegistry.Add(new Tuple<Type, PackedScene>(rootNodeScript, packedScene));
            }
        }
    }

    public PackedScene? GetActorPrefabByIndex(int index)
    {
        return index < _actorRegistry.Count ? _actorRegistry[index].Item2 : null;
    }

    public Type? GetActorTypeByIndex(int index)
    {
        return index < _actorRegistry.Count ? _actorRegistry[index].Item1 : null;
    }

    public int GetActorIndexByPath(string fullResPath)
    {
        for(int i = 0; i < _actorRegistry.Count; i++)
        {
            if (_actorRegistry[i].Item2.ResourcePath == fullResPath)
            {
                return i;
            }
        }

        throw new ArgumentException();
    }
    public int GetActorIndexFromPackedScene(PackedScene? scene)
    {
        if (scene == null)
            throw new ArgumentException();
        return GetActorIndexByPath(scene.ResourcePath);
    }

    public PackedScene? GetBuffPrefabByIndex(int index)
    {
        return index < _buffRegistry.Count ? _buffRegistry[index].Item2 : null;
    }

    public Type? GetBuffTypeByIndex(int index)
    {
        return index < _buffRegistry.Count ? _buffRegistry[index].Item1 : null;
    }
    public int GetBuffIndexByPath(string fullResPath)
    {
        for(int i = 0; i < _buffRegistry.Count; i++)
        {
            if (_buffRegistry[i].Item2.ResourcePath == fullResPath)
            {
                return i;
            }
        }

        throw new ArgumentException();    }
    public int GetBuffIndexFromPackedScene(PackedScene? scene)
    {
        if (scene == null)
            throw new ArgumentException();
        return GetBuffIndexByPath(scene.ResourcePath);
    }

    public PackedScene? GetControllerPrefabByIndex(int index)
    {
        return index < _controllerRegistry.Count ? _controllerRegistry[index].Item2 : null;
    }

    public Type? GetControllerTypeByIndex(int index)
    {
        return index < _controllerRegistry.Count ? _controllerRegistry[index].Item1 : null;
    }
    public int GetControllerIndexByPath(string fullResPath)
    {
        for(int i = 0; i < _controllerRegistry.Count; i++)
        {
            if (_controllerRegistry[i].Item2.ResourcePath == fullResPath)
            {
                return i;
            }
        }

        throw new ArgumentException();    }

    public int GetControllerIndexFromPackedScene(PackedScene? scene)
    {
        if (scene == null)
            throw new ArgumentException();
        return GetControllerIndexByPath(scene.ResourcePath);
    }
}
