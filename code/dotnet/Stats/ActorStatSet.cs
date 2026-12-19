using System;
using System.Collections.Generic;
using System.Linq;
using AvoidClaws.Attributes;
using AvoidClaws.Data.State;

namespace AvoidClaws.Stats;

/// <summary>
///     All stats of a single actor. Registering and adding rates can happen in any order.
/// </summary>
public sealed class ActorStatSet
{
    private readonly Dictionary<StatId, ActorStat> _stats = new();
    private readonly HashSet<IStatSource> _sources = new(ReferenceEqualityComparer.Instance);

    private readonly List<ActorStat> _ordered = new();
    private bool _orderDirty = true;

    public IReadOnlyCollection<ActorStat> All => _stats.Values;

    /// <summary>The owning actor's attributes, which stat bounds and rates read from</summary>
    internal ActorAttributeSet AttributeSet { get; init; } = null!;

    /// <summary>
    ///     Registered stats sorted by id, identical on every peer. Used for ticking and serialization.
    /// </summary>
    private List<ActorStat> Ordered
    {
        get
        {
            if (_orderDirty)
            {
                _ordered.Clear();
                _ordered.AddRange(_stats.Values.Where(x => x.IsRegistered).OrderBy(x => x.Id.Name, StringComparer.Ordinal));
                _orderDirty = false;
            }

            return _ordered;
        }
    }

    /// <summary>
    ///     Provides the stat. If several sources register the same id, the earliest one still attached defines its bounds.
    /// </summary>
    public ActorStat Register
    (
        IStatSource source,
        StatId id,
        float initialValue,
        StatBound min,
        StatBound max,
        StatMaxChangeMode maxChangeMode = StatMaxChangeMode.Clamp
    )
    {
        ActorStat stat = Get(id);
        stat.Register(source, initialValue, min, max, maxChangeMode);
        _orderDirty = true;
        return stat;
    }

    /// <summary>
    ///     Adds a constant rate (per second, negative drains). No effect until something registers the stat.
    /// </summary>
    public StatRateModifier AddRate(IStatSource source, StatId id, float perSecond)
    {
        return Get(id).AddRate(source, null, perSecond);
    }

    /// <summary>
    ///     Adds a rate that follows an attribute's value times 'scale' (e.g. -1 to drain by the attribute)
    /// </summary>
    public StatRateModifier AddRate(IStatSource source, StatId id, AttributeId perSecondAttribute, float scale = 1f)
    {
        return Get(id).AddRate(source, perSecondAttribute, scale);
    }

    /// <summary>
    ///     Removes one rate early. Not needed for cleanup, detaching the source handles that.
    /// </summary>
    public void RemoveRate(StatRateModifier modifier)
    {
        modifier.Stat.RemoveRate(modifier);
    }

    /// <summary>
    ///     Gets the stat, creating an unregistered one if needed. The reference is safe to cache.
    /// </summary>
    public ActorStat Get(StatId id)
    {
        if (!_stats.TryGetValue(id, out ActorStat? stat))
        {
            stat = new ActorStat { Id = id, AttributeSet = AttributeSet };
            _stats.Add(id, stat);
        }

        return stat;
    }

    /// <summary>
    ///     Current value of the stat, or the fallback if nothing has registered it
    /// </summary>
    public float GetCurrent(StatId id, float fallback = 0f)
    {
        return _stats.TryGetValue(id, out ActorStat? stat) && stat.IsRegistered ? stat.Current : fallback;
    }

    /// <summary>
    ///     Sets every registered stat to its max
    /// </summary>
    public void FillAll()
    {
        List<ActorStat> ordered = Ordered;
        for (int i = 0; i < ordered.Count; i++)
            ordered[i].Fill();
    }

    /// <summary>
    ///     Lets the source register its stats. Does nothing if it is already attached.
    /// </summary>
    internal void Attach(IStatSource source)
    {
        if (_sources.Add(source))
            source.RegisterStats(this);
    }

    /// <summary>
    ///     Removes every registration and rate belonging to the source
    /// </summary>
    internal void Detach(IStatSource source)
    {
        _sources.Remove(source);

        foreach (ActorStat stat in _stats.Values.ToArray())
            stat.RemoveSource(source);

        _orderDirty = true;
    }

    /// <summary>
    ///     Applies every stat's rates over the given time, in a deterministic order
    /// </summary>
    internal void Tick(float delta)
    {
        List<ActorStat> ordered = Ordered;
        for (int i = 0; i < ordered.Count; i++)
            ordered[i].Tick(delta);
    }

    /// <summary>
    ///     Writes the registered stat count, then each current value
    /// </summary>
    internal void WriteState(ObjectState state)
    {
        List<ActorStat> ordered = Ordered;
        state.Put((uint)ordered.Count);
        for (int i = 0; i < ordered.Count; i++)
            state.Put(ordered[i].Current);
    }

    /// <summary>
    ///     Reads what <see cref="WriteState" /> wrote. Values are skipped if the stat count differs, so the stream stays aligned.
    /// </summary>
    internal void ReadState(ObjectState state)
    {
        uint count = state.ReadUInt();
        List<ActorStat> ordered = Ordered;

        if (count != ordered.Count)
        {
            for (uint i = 0; i < count; i++)
                state.ReadFloat();
            return;
        }

        for (int i = 0; i < ordered.Count; i++)
            ordered[i].ApplyState(state.ReadFloat());
    }
}
