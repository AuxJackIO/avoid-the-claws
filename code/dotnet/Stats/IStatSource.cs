namespace AvoidClaws.Stats;

/// <summary>
///     Anything that can register stats or add rate modifiers on an actor (components, buffs, etc.)
/// </summary>
public interface IStatSource
{
    /// <summary>
    ///     Called once by the owning actor, after attributes are registered and before 'Start'. Register stats and add rates here.
    ///     Everything added with this object as the source is removed automatically when it is detached.
    /// </summary>
    public void RegisterStats(ActorStatSet stats);
}
