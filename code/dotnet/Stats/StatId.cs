namespace AvoidClaws.Stats;

/// <summary>
///     Identifies an actor stat. Compared by name, can be declared anywhere.
/// </summary>
public readonly record struct StatId(string Name)
{
    public override string ToString()
    {
        return Name;
    }
}
