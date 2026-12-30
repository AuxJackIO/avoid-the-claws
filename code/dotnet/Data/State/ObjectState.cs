#region

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using AvoidClaws.Extensions;
using AvoidClaws.Networking.Data;
using Godot;
using LiteNetLib.Utils;

#endregion

namespace AvoidClaws.Data.State;

public record ObjectState : INetSerializable
{
    public KableId ObjectId { get; set; }
    public KableConnection AuthorityConnection { get; set; } = KableConnection.Empty;
    public uint NetworkTick { get; set; }
    public static readonly ObjectState BlankStateRef = new();

    private readonly List<byte> _customBytes = [];
    private readonly List<uint> _customUInts = [];
    private readonly List<float> _customFloats = [];
    private readonly List<Vector3> _customVectors = [];

    private int _byteReadPos;
    private int _uintReadPos;
    private int _floatReadPos;
    private int _vectorReadPos;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(ObjectId);
        writer.Put(AuthorityConnection.ConnectionId);
        writer.Put(NetworkTick);

        writer.PutSpan(CollectionsMarshal.AsSpan(_customBytes));
        writer.PutSpan(CollectionsMarshal.AsSpan(_customUInts));
        writer.PutSpan(CollectionsMarshal.AsSpan(_customFloats));
        writer.PutVector3List(_customVectors);
    }

    public void Deserialize(NetDataReader reader)
    {
        ObjectId = new KableId(reader.GetUInt());
        AuthorityConnection = KableConnection.ResolveReference(reader.GetUInt(), AuthorityConnection);
        NetworkTick = reader.GetUInt();

        ResetCustoms();

        reader.ReadByteArrayInto(_customBytes);
        reader.ReadUIntArrayInto(_customUInts);
        reader.ReadFloatArrayInto(_customFloats);
        reader.ReadVector3ArrayInto(_customVectors);
    }

    /// <summary>
    ///     Overwrites this state with the other's values, sharing nothing with it
    /// </summary>
    public void CopyFrom(ObjectState other)
    {
        if (ReferenceEquals(this, other))
            return;

        ObjectId = other.ObjectId;
        AuthorityConnection = other.AuthorityConnection;
        NetworkTick = other.NetworkTick;

        ResetCustoms();

        _customBytes.AddRange(other._customBytes);
        _customUInts.AddRange(other._customUInts);
        _customFloats.AddRange(other._customFloats);
        _customVectors.AddRange(other._customVectors);
    }

    public void ResetCustoms()
    {
        _customBytes.Clear();
        _customUInts.Clear();
        _customFloats.Clear();
        _customVectors.Clear();

        ResetReadPositions();
    }

    public void Put(byte val)
    {
        _customBytes.Add(val);
    }

    public void Put(uint val)
    {
        _customUInts.Add(val);
    }

    public void Put(float val)
    {
        _customFloats.Add(val);
    }

    public void Put(Vector3 val)
    {
        _customVectors.Add(val);
    }

    public void Put(Vector2 val)
    {
        _customFloats.Add(val.X);
        _customFloats.Add(val.Y);
    }

    /// <summary>
    ///     Writes all inputs, excluding their NetworkTick
    /// </summary>
    public void PutInputs(in ControllerInputs inputs)
    {
        Put(inputs.MoveInput);
        Put(inputs.LookInput);
        Put(inputs.AttackInputsPacked);
        Put(inputs.ActionInputsPacked);
    }

    /// <summary>
    ///     Resets all read cursor positions
    /// </summary>
    public void ResetReadPositions()
    {
        _byteReadPos = 0;
        _uintReadPos = 0;
        _floatReadPos = 0;
        _vectorReadPos = 0;
    }

    public byte ReadByte()
    {
        return _customBytes[_byteReadPos++];
    }

    public uint ReadUInt()
    {
        return _customUInts[_uintReadPos++];
    }

    public float ReadFloat()
    {
        return _customFloats[_floatReadPos++];
    }

    public Vector3 ReadVector3()
    {
        return _customVectors[_vectorReadPos++];
    }

    public Vector2 ReadVector2()
    {
        return new Vector2(ReadFloat(), ReadFloat());
    }

    /// <summary>
    ///     Reads inputs written by <see cref="PutInputs"/>, target keeps its NetworkTick
    /// </summary>
    public void ReadInputsInto(ref ControllerInputs target)
    {
        target.MoveInput = ReadVector2();
        target.LookInput = ReadVector2();
        target.AttackInputsPacked = ReadByte();
        target.ActionInputsPacked = ReadByte();
    }

    public int UIntCount => _customUInts.Count;
    public int FloatCount => _customFloats.Count;

    public uint PeekUIntAtIndex(int index)
    {
        if (index >= 0 && index < _customUInts.Count)
            return _customUInts[index];
        throw new IndexOutOfRangeException();
    }

    public float PeekFloatAtIndex(int index)
    {
        if (index >= 0 && index < _customFloats.Count)
            return _customFloats[index];
        throw new IndexOutOfRangeException();
    }

    public Vector3 PeekVector3AtIndex(int index)
    {
        if(index >= 0 && index < _customVectors.Count)
            return _customVectors[index];
        throw new IndexOutOfRangeException();
    }

}