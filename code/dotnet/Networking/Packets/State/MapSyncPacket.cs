#region

using System.Collections.Generic;
using System.Linq;
using AvoidClaws.Networking.Data;
using LiteNetLib.Utils;

#endregion

namespace AvoidClaws.Networking.Packets.State;

/// <summary>
///     Sent to a joining client first: which map to load, a checksum to verify both sides have the same copy,
///     and which of the map's pre-placed objects still exist on the server.
/// </summary>
public record MapSyncPacket : IGamePacket
{
    public string MapResourcePath { get; set; } = "";
    public ulong MapObjectsChecksum { get; set; }
    public uint[] AliveMapObjectIds { get; set; } = [];

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(MapResourcePath);
        writer.Put(MapObjectsChecksum);
        writer.PutArray(AliveMapObjectIds);
    }

    public void Deserialize(NetDataReader reader)
    {
        MapResourcePath = reader.GetString();
        MapObjectsChecksum = reader.GetULong();
        AliveMapObjectIds = reader.GetUIntArray();
    }
}
