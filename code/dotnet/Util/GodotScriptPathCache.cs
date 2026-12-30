#region

using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Reflection;
using Godot;

#endregion

namespace AvoidClaws.Util;

/// <summary> Workaround for an existing GodotEngine limitation; credit to https://github.com/godotengine/godot-proposals/issues/12294#issuecomment-2863416156 </summary>
public static class GodotScriptPathCache
{
    private static readonly ConcurrentDictionary<Type, string> TypeToPath          = new ConcurrentDictionary<Type, string>();
    private static readonly ConcurrentDictionary<string, Type> PathToType          = new ConcurrentDictionary<string, Type>();
    private static readonly Type                               GodotObject         = typeof(GodotObject);
    private static readonly Type                               ScriptPathAttribute = typeof(ScriptPathAttribute);

    static GodotScriptPathCache()
    {
        AppDomain.CurrentDomain.AssemblyLoad += (sender, args) => CacheScriptsInAssembly(args.LoadedAssembly);
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            CacheScriptsInAssembly(assembly);
        }

        void CacheScriptsInAssembly(Assembly assembly)
        {
            foreach (Type type in assembly
                                 .GetTypes()
                                 .Where(t => t.IsClass)
                                 .Where(t => t.IsSubclassOf(GodotObject)))
                // get script path attribute
            {
                if (type.GetCustomAttributes(ScriptPathAttribute, false).FirstOrDefault() is ScriptPathAttribute scriptPath)
                {
                    TypeToPath[type]            = scriptPath.Path;
                    PathToType[scriptPath.Path] = type;
                }
            }
        }
    }

    public static bool TryGetScriptPath(Type type, out string path) => TypeToPath.TryGetValue(type, out path);

    public static Script GetScriptFromType(Type type)
    {
        if (TryGetScriptPath(type, out string path))
            return GD.Load<Script>(path);
        throw new InvalidOperationException("Script path not found in cache.");
    }

    public static Script GetScriptFromType<T>() => GetScriptFromType(typeof(T));

    public static bool TryGetTypeFromPath(string path, out Type type) => PathToType.TryGetValue(path, out type);
}