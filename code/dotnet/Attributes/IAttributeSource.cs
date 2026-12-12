namespace AvoidClaws.code.dotnet.Attributes;

/// <summary>
///     Anything that can register and/or modify attributes on an actor (components, buffs, etc.)
/// </summary>
public interface IAttributeSource
{
    /// <summary>
    ///     Called once by the owning actor, before 'Start'. Register attributes and add modifiers here.
    ///     Everything added with this object as the source is removed automatically when it is detached.
    /// </summary>
    public void RegisterAttributes(ActorAttributeSet attributes);
}
