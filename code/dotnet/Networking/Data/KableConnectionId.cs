namespace AvoidClaws.Networking.Data;

/// <summary>
///     The raw id of a <see cref="KableConnection"/>
/// </summary>
public readonly record struct KableConnectionId(uint Id)
{
    public bool IsValid => Id != 0;


    public override string ToString()
    {
        return Id.ToString();
    }
}