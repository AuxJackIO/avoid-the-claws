#region

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using AvoidClaws.Data.State;
using Godot;
using LiteNetLib.Utils;

#endregion

namespace AvoidClaws.Testing.Tests;

/// <summary>
///     Serializes every <see cref="INetSerializable" /> (defaults + filled values), deserializes into a fresh instance, then asserts all bytes were consumed and re-serializing yields
///     identical bytes. Catches write/read width mismatches.
/// </summary>
[NetworkTest("serialization_roundtrip", Clients = 0, MinClients = 0, Description = "Every INetSerializable reads back exactly what it wrote")]
public class SerializationRoundTripTest : NetworkTest
{
    /// <summary> Pure in-process test: no hosting or joining </summary>
    public override Task Setup(TestContext ctx) => Task.CompletedTask;

    /// <summary> Round-trips every discovered type and fails listing all mismatches </summary>
    public override async Task RunServer(TestContext ctx)
    {
        await ctx.WaitSeconds(1);

        List<string> failures     = new List<string>();
        List<string> skipped      = new List<string>();
        int          checkedCount = 0;

        foreach (Type type in DiscoverSerializables())
        {
            if (!type.IsValueType && type.GetConstructor(Type.EmptyTypes) == null)
            {
                skipped.Add(type.Name);
                continue;
            }

            foreach (bool filled in new[] { false, true })
            {
                string pass = filled ? "filled" : "defaults";
                try
                {
                    INetSerializable original = (INetSerializable)Activator.CreateInstance(type)!;
                    Fill(original, filled);

                    string? error = RoundTrip(type, original);
                    if (error != null)
                        failures.Add($"{type.Name} [{pass}]: {error}");
                }
                catch (Exception e)
                {
                    failures.Add($"{type.Name} [{pass}]: threw {e.GetType().Name}: {e.Message}");
                }

                checkedCount++;
            }
        }

        ctx.Log($"Round-tripped {checkedCount} cases, skipped (no parameterless ctor): {string.Join(", ", skipped)}");
        TestContext.Assert(failures.Count == 0, "Serialization round-trip mismatches:\n  " + string.Join("\n  ", failures));
    }

    /// <summary> Serialize, deserialize into a fresh instance, re-serialize; returns an error description or null </summary>
    private static string? RoundTrip(Type type, INetSerializable original)
    {
        NetDataWriter first = new NetDataWriter();
        original.Serialize(first);
        byte[] firstBytes = first.CopyData();

        INetSerializable copy   = (INetSerializable)Activator.CreateInstance(type)!;
        NetDataReader    reader = new NetDataReader(firstBytes);
        copy.Deserialize(reader);

        if (reader.AvailableBytes != 0)
            return $"{reader.AvailableBytes} unread byte(s) of {firstBytes.Length}";

        NetDataWriter second = new NetDataWriter();
        copy.Serialize(second);
        byte[] secondBytes = second.CopyData();

        if (secondBytes.Length != firstBytes.Length)
            return $"re-serialized length {secondBytes.Length} != {firstBytes.Length}";

        for (int i = 0; i < firstBytes.Length; i++)
        {
            if (firstBytes[i] != secondBytes[i])
                return $"re-serialized bytes differ at offset {i}";
        }

        return null;
    }

    /// <summary> All concrete INetSerializable types in the game assembly </summary>
    private static IEnumerable<Type> DiscoverSerializables()
    {
        return typeof(SerializationRoundTripTest)
              .Assembly
              .GetTypes()
              .Where(t => !t.IsAbstract && !t.IsInterface && !t.IsGenericTypeDefinition && typeof(INetSerializable).IsAssignableFrom(t))
              .OrderBy(t => t.FullName);
    }

    /// <summary>
    ///     Sample mode: sets every public settable property to a distinct non-default value, where one is known. Otherwise, only replaces nulls with zero values, mirroring how real code
    ///     always initializes them.
    /// </summary>
    private static void Fill(object target, bool sample)
    {
        int seed = 1;
        foreach (PropertyInfo property in target.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!property.CanWrite || property.SetMethod?.IsPublic != true || property.GetIndexParameters().Length > 0)
                continue;

            object? value = sample ? SampleValue(property.PropertyType, seed++) : null;
            value ??= NestedValue(property.PropertyType, property.GetValue(target), sample);
            if (value != null)
                property.SetValue(target, value);
        }
    }

    /// <summary> Filled nested serializable, or zero value for a null id-like / list property; null if nothing to set </summary>
    private static object? NestedValue(Type type, object? current, bool sample)
    {
        if (type.IsValueType && typeof(INetSerializable).IsAssignableFrom(type))
        {
            object nested = current ?? Activator.CreateInstance(type)!;
            Fill(nested, sample);
            return nested;
        }

        if (current != null)
            return null;

        ConstructorInfo? uintCtor = type.GetConstructor(new[] { typeof(uint) });
        if (uintCtor != null)
            return uintCtor.Invoke(new object[] { 0u });

        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
            return Activator.CreateInstance(type);

        return null;
    }

    /// <summary> Distinct non-default value for a type, or null if unsupported </summary>
    private static object? SampleValue(Type type, int seed)
    {
        if (type.IsEnum)
        {
            Array values = Enum.GetValues(type);
            return values.Length > 1 ? values.GetValue(1) : null;
        }

        if (type == typeof(bool))
            return true;
        if (type == typeof(byte))
            return (byte)(0x10 + seed);
        if (type == typeof(sbyte))
            return (sbyte)(0x10 + seed);
        if (type == typeof(short))
            return (short)(0x1200 + seed);
        if (type == typeof(ushort))
            return (ushort)(0x1200 + seed);
        if (type == typeof(int))
            return 0x123400 + seed;
        if (type == typeof(uint))
            return (uint)(0x123400 + seed);
        if (type == typeof(long))
            return 0x12345600L + seed;
        if (type == typeof(ulong))
            return (ulong)(0x12345600L + seed);
        if (type == typeof(float))
            return 1.5f + seed;
        if (type == typeof(double))
            return 2.5 + seed;
        if (type == typeof(string))
            return $"sample{seed}";
        if (type == typeof(Vector3))
            return new Vector3(seed, seed + 1, seed + 2);
        if (type == typeof(uint[]))
            return new uint[] { (uint)seed, (uint)seed + 1, (uint)seed + 2 };
        if (type == typeof(ObjectState))
            return SampleObjectState(seed);
        if (type == typeof(List<ObjectState>))
            return new List<ObjectState> { SampleObjectState(seed), SampleObjectState(seed + 1) };

        ConstructorInfo? uintCtor = type.GetConstructor(new[] { typeof(uint) });
        if (uintCtor != null)
            return uintCtor.Invoke(new object[] { (uint)(0x5600 + seed) });

        return null;
    }

    /// <summary> ObjectState with ids + one value in every custom channel </summary>
    private static ObjectState SampleObjectState(int seed)
    {
        ObjectState state = new ObjectState();
        Fill(state, true);
        state.Put((byte)seed);
        state.Put((uint)(0x7700 + seed));
        state.Put(3.25f + seed);
        state.Put(new Vector3(seed, -seed, seed * 2));
        return state;
    }
}