#region

using System;
using System.Collections.Concurrent;
using System.Text;

#endregion

namespace AvoidClaws.Util;

public static class HashHelper
{
    private static readonly ConcurrentDictionary<Type, ulong> _typeHashes = new();

    // FNV-1a hashing algorithm
    public static ulong FastHash(byte[] bytes)
    {
        const ulong fnv64Offset = 14695981039346656037;
        const ulong fnv64Prime = 0x100000001b3;
        var hash = fnv64Offset;

        for (var i = 0; i < bytes.Length; i++)
        {
            hash ^= bytes[i];
            hash *= fnv64Prime;
        }

        return hash;
    }

    public static ulong FastHash(string input)
    {
        return FastHash(Encoding.UTF8.GetBytes(input));
    }

    /// <summary>
    ///     Hash of the type's full name, computed once per type
    /// </summary>
    public static ulong FastHash(Type input)
    {
        return _typeHashes.GetOrAdd(input, static type => ComputeTypeHash(type));
    }

    private static ulong ComputeTypeHash(Type input)
    {
        return FastHash(input.Assembly.FullName + input.Assembly.GetName().Version + input.FullName);
    }

    public static ulong FastHash<T>()
    {
        return TypeHash<T>.Value;
    }

    /// <summary>
    ///     Per type storage, skips the dictionary lookup
    /// </summary>
    private static class TypeHash<T>
    {
        public static readonly ulong Value = FastHash(typeof(T));
    }
}