#region

using AvoidClaws.Actors;
using AvoidClaws.Attributes;
using AvoidClaws.Glue;
using AvoidClaws.Stats;

#endregion

namespace AvoidClaws.Buffs;

/// <summary> Essentially an 'IComponent' that can be added/removed during gameplay as needed onto *any* desired GameActor </summary>
public interface IBuff
    : IGameObject,
      IAttributeSource,
      IStatSource
{
    IActor? ParentActor { get; }

    /// <summary> If a buff has already been previously attached to an IActor and then removed, mark buff as dirty </summary>
    bool IsDirty { get; }

    void OnAttachedHandler(IActor parentActor, uint tick);
    void OnDetachedHandler(uint   tick);
}