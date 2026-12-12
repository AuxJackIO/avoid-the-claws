namespace AvoidClaws.code.dotnet.Attributes;

/// <summary>
///     Identifies an actor attribute. Compared by name, can be declared anywhere.
/// </summary>
public readonly record struct AttributeId(string Name)
{
    public override string ToString()
    {
        return Name;
    }
}
