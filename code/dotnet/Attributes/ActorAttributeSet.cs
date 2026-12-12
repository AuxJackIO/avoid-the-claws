using System.Collections.Generic;
using System.Linq;

namespace AvoidClaws.code.dotnet.Attributes;

/// <summary>
///     All attributes of a single actor. Registering and modifying can happen in any order.
/// </summary>
public sealed class ActorAttributeSet
{
    private readonly Dictionary<AttributeId, ActorAttribute> _attributes = new();
    private readonly HashSet<IAttributeSource> _sources = new(ReferenceEqualityComparer.Instance);

    public IReadOnlyCollection<ActorAttribute> All => _attributes.Values;

    /// <summary>
    ///     Provides the base value of an attribute. If several sources register the same id, the earliest
    ///     one still attached is used.
    /// </summary>
    public ActorAttribute Register
    (
        IAttributeSource source,
        AttributeId id,
        float baseValue,
        float min = float.NegativeInfinity,
        float max = float.PositiveInfinity
    )
    {
        ActorAttribute attribute = Get(id);
        attribute.Register(source, baseValue, min, max);
        return attribute;
    }

    /// <summary>
    ///     Adds a modifier. It has no visible effect until something registers the attribute.
    /// </summary>
    public AttributeModifier AddModifier(IAttributeSource source, AttributeId id, ModifierOperation operation, float value)
    {
        return Get(id).AddModifier(source, operation, value);
    }

    /// <summary>
    ///     Removes one modifier early. Not needed for cleanup, detaching the source handles that.
    /// </summary>
    public void RemoveModifier(AttributeModifier modifier)
    {
        modifier.Attribute.RemoveModifier(modifier);
    }

    /// <summary>
    ///     Gets the attribute, creating an unregistered one if needed. The reference is safe to cache.
    /// </summary>
    public ActorAttribute Get(AttributeId id)
    {
        if (!_attributes.TryGetValue(id, out ActorAttribute? attribute))
        {
            attribute = new ActorAttribute(id);
            _attributes.Add(id, attribute);
        }

        return attribute;
    }

    /// <summary>
    ///     Final value of the attribute, or the fallback if nothing has registered it
    /// </summary>
    public float GetValue(AttributeId id, float fallback = 0f)
    {
        return _attributes.TryGetValue(id, out ActorAttribute? attribute) && attribute.IsRegistered
            ? attribute.Value
            : fallback;
    }

    /// <summary>
    ///     Lets the source register its attributes. Does nothing if it is already attached.
    /// </summary>
    internal void Attach(IAttributeSource source)
    {
        if (_sources.Add(source))
            source.RegisterAttributes(this);
    }

    /// <summary>
    ///     Removes every registration and modifier belonging to the source
    /// </summary>
    internal void Detach(IAttributeSource source)
    {
        _sources.Remove(source);

        // Copied because 'Changed' handlers may look up, and so create, other attributes
        foreach (ActorAttribute attribute in _attributes.Values.ToArray())
            attribute.RemoveSource(source);
    }
}
