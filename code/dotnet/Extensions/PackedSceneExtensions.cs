using System;
using AvoidClaws.Util;
using Godot;

namespace AvoidClaws.Extensions;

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