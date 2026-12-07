using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AvoidClaws.code.dotnet.Util;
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
                    if (GodotScriptPathCache.TryGetTypeFromPath(csharpScript.ResourcePath, out Type result))
                    {
                        return result;
                    }
                }
            }
        }

        return null;
    }
}