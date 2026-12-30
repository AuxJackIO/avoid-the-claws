#region

using System.Collections.Generic;
using AvoidClaws.Data.State;
using LiteNetLib.Utils;

#endregion

namespace AvoidClaws.Networking.Data;

public struct NetworkState : INetSerializable
{
    public uint NetworkTick         { get; set; }
    public byte TickRolloverCounter { get; set; }

    public bool FinishedInitialSync { get; set; }

    public List<ObjectState>? ObjectStates { get; set; }

    private List<ObjectState>? _deserializedStatesPool;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(NetworkTick);
        writer.Put(FinishedInitialSync);

        writer.Put((ushort)(ObjectStates?.Count ?? 0));
        if (ObjectStates == null)
            return;

        foreach (ObjectState objectState in ObjectStates)
        {
            objectState.Serialize(writer);
        }
    }

    public void Deserialize(NetDataReader reader)
    {
        Reset();

        NetworkTick         = reader.GetUInt();
        FinishedInitialSync = reader.GetBool();

        ObjectStates            ??= new List<ObjectState>();
        _deserializedStatesPool ??= new List<ObjectState>();

        ushort count = reader.GetUShort();
        for (int i = 0; i < count; i++)
        {
            if (i == _deserializedStatesPool.Count)
                _deserializedStatesPool.Add(new ObjectState());

            ObjectState objectState = _deserializedStatesPool[i];
            objectState.Deserialize(reader);
            ObjectStates.Add(objectState);
        }
    }

    /// <summary> Resets the packets list & array data so this struct ref can be recycled </summary>
    public void Reset()
    {
        ObjectStates ??= new List<ObjectState>();
        ObjectStates.Clear();
    }
}