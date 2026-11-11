using System;
using System.Reflection;
using Godot;

namespace AvoidClaws.code.dotnet.Extensions;

public static class PackedSceneExtensions
{
    /// <summary>
    /// Gets the C# Type of this packed scene's root node
    /// </summary>
    public static Type? GetRootNodeType(this PackedScene packedScene)
    {
        SceneState state = packedScene.GetState();
        if (state.GetNodeCount() == 0)
            return null;

        for (int i = 0; i < state.GetNodePropertyCount(0); i++)
        {
            if (state.GetNodePropertyName(0, i) == "script")
            {
                Variant scriptVariant = state.GetNodePropertyValue(0, i);
                if (scriptVariant.AsGodotObject() is CSharpScript csharpScript)
                {
                    string globalName = csharpScript.GetGlobalName();
                    if (string.IsNullOrEmpty(globalName)) 
                        continue;
                    
                    foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        foreach (Type type in assembly.GetTypes())
                        {
                            if (type.Name == globalName && typeof(Node).IsAssignableFrom(type))
                                return type;
                        }
                    }
                }
            }
        }

        string builtInTypeName = state.GetNodeType(0);
        return Type.GetType($"Godot.{builtInTypeName}, GodotSharp");
    }
}