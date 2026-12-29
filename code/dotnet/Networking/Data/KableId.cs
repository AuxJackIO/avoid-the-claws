#region

using System;

#endregion

namespace AvoidClaws.Networking.Data;

/// <summary>
///     Immutable network id of a <see cref="IKableObject"/>. Default value is <see cref="Empty"/>.
/// </summary>
public readonly record struct KableId(uint RawId) : IComparable<KableId>
{
    public static readonly KableId Empty = new(0);

    public bool IsValid => RawId != 0;


    public override string ToString()
    {
        return RawId.ToString();
    }

    public int CompareTo(KableId other)
    {
        return RawId.CompareTo(other.RawId);
    }
}