#region

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AvoidClaws.Util;
using Godot;
using Microsoft.Extensions.Logging;

#endregion

namespace AvoidClaws.Services;

public partial class DependencyManager
    : Node,
      IService
{
    private static readonly ILogger<DependencyManager> Log = GameLogger.CreateLogger<DependencyManager>();

    private readonly List<object>   _injectables = new List<object>();
    private readonly List<IService> _services    = new List<IService>();

    private List<Node> _nodeSearchBuffer = new List<Node>();

    public void ReconstructDependencies()
    {
        _injectables.Clear();
        _services.Clear();
        _nodeSearchBuffer.Clear();
        AddServiceUnique(this);
        GetChildrenFromInto(GetTree().Root, ref _nodeSearchBuffer);
        _nodeSearchBuffer.ForEach(OnNodeAdded);
    }

    public void ReinjectDependencies()
    {
        _injectables.ForEach(InjectServicesInto);
    }


    public override void _EnterTree()
    {
        ReconstructDependencies();
        ReinjectDependencies();
        GetTree().NodeAdded   += OnNodeAdded;
        GetTree().NodeRemoved += OnNodeRemoved;
    }

    public override void _ExitTree()
    {
        GetTree().NodeAdded   -= OnNodeAdded;
        GetTree().NodeRemoved -= OnNodeRemoved;
    }

    private void OnNodeAdded(Node node)
    {
        if (node == this)
            return;

        if (node is IService nodeService)
            AddServiceUnique(nodeService);

        RegisterInjectable(node);
    }

    /// <summary>
    ///     Injects services into the target, now and whenever new services are added. Nodes are registered automatically, only call this for objects that aren't in the scene tree.
    /// </summary>
    public void RegisterInjectable(object target)
    {
        if (!IsInjectable(target) || _injectables.Contains(target))
            return;

        _injectables.Add(target);
        InjectServicesInto(target);
    }

    private void OnNodeRemoved(Node node)
    {
        if (node == this)
            return;

        if (node is IService nodeService)
            RemoveService(nodeService);

        if (_injectables.Contains(node))
            _injectables.Remove(node);
    }

    public void InjectServicesInto(object target)
    {
        if (!IsInjectable(target))
            return;

        foreach (FieldInfo? field in target
                                    .GetType()
                                    .GetFields
                                         (
                                          BindingFlags.Instance
                                        | BindingFlags.NonPublic
                                        | BindingFlags.Public
                                         )
                )
        {
            if (!Attribute.IsDefined(field, typeof(InjectAttribute)))
                continue;

            object? service = ResolveLogger(field.FieldType, target) ?? GetService(field.FieldType);
            field.SetValue(target, service);
        }

        foreach (PropertyInfo? propertyInfo in target
                                              .GetType()
                                              .GetProperties
                                                   (
                                                    BindingFlags.Instance
                                                  | BindingFlags.NonPublic
                                                  | BindingFlags.Public
                                                   )
                )
        {
            if (!Attribute.IsDefined(propertyInfo, typeof(InjectAttribute)))
                continue;

            object? service = ResolveLogger(propertyInfo.PropertyType, target) ?? GetService(propertyInfo.PropertyType);
            if (service == null)
                continue;

            if (!propertyInfo.CanWrite)
            {
                MethodInfo? setter = propertyInfo.GetSetMethod(true);
                if (setter == null)
                {
                    // If there is no setter at all for this PropertyInfo, then the DotNet compiler still
                    // has a hidden 'Backing Field' property that we can find via reflection and write to.
                    string? backingFieldName = $"<{propertyInfo.Name}>k__BackingField";
                    FieldInfo? backingField = propertyInfo.DeclaringType?.GetField
                        (
                         backingFieldName,
                         BindingFlags.Instance | BindingFlags.NonPublic
                        );

                    if (backingField != null)
                        backingField.SetValue(target, service);

                    continue;
                }

                setter?.Invoke(target, [service]);
                continue;
            }

            propertyInfo.SetValue(target, service);
        }
    }

    private bool IsInjectable(object target)
    {
        foreach (FieldInfo? field in target
                                    .GetType()
                                    .GetFields
                                         (
                                          BindingFlags.Instance
                                        | BindingFlags.NonPublic
                                        | BindingFlags.Public
                                         )
                )
        {
            if (Attribute.IsDefined(field, typeof(InjectAttribute)))
                return true;
        }

        foreach (PropertyInfo? propertyInfo in target
                                              .GetType()
                                              .GetProperties
                                                   (
                                                    BindingFlags.Instance
                                                  | BindingFlags.NonPublic
                                                  | BindingFlags.Public
                                                   )
                )
        {
            if (Attribute.IsDefined(propertyInfo, typeof(InjectAttribute)))
                return true;
        }

        return false;
    }

    /// <summary> Builds loggers for Typed-ILogger and generic ILogger. </summary>
    private static object? ResolveLogger(Type memberType, object target)
    {
        if (memberType == typeof(ILogger))
            return GameLogger.CreateLogger(target.GetType());

        if (memberType.IsGenericType && memberType.GetGenericTypeDefinition() == typeof(ILogger<>))
            return Activator.CreateInstance(typeof(Logger<>).MakeGenericType(memberType.GenericTypeArguments), GameLogger.Factory);

        return null;
    }

    public object? GetService(Type serviceType) => _services.FirstOrDefault(serviceType.IsInstanceOfType);

    public void AddServiceUnique(IService value)
    {
        if (_services.Exists(x => value.GetType().IsInstanceOfType(x)))
            return;

        _services.Add(value);

        _injectables.ForEach(InjectServicesInto);

        Log.LogDebug("Registered service type: {ServiceType}", value.GetType().FullName);
    }

    private void RemoveService(IService value)
    {
        _services.Remove(value);
    }

    private static void GetChildrenFromInto(Node rootNode, ref List<Node> collectionRef)
    {
        collectionRef.AddRange(rootNode.GetChildren());
        foreach (Node? child in rootNode.GetChildren())
        {
            GetChildrenFromInto(child, ref collectionRef);
        }
    }
}