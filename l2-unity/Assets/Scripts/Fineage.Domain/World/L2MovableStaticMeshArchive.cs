using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

/// <summary>Shipped <c>&lt;tile&gt;_MovableStaticMesh.bytes</c> (magic <c>L2MS</c>).</summary>
public static class L2MovableStaticMeshArchive
{
    public const string Magic = "L2MS";
    public const int Version = 2;

    public sealed class ReadResult
    {
        public readonly List<L2MovableStaticMeshRecord> Records = new List<L2MovableStaticMeshRecord>();
        public int Version;
        public bool HasPrePivot => Version >= 2;
        public string Error;
    }

    public static bool TryRead(byte[] bytes, out ReadResult result)
    {
        result = new ReadResult();
        if (bytes == null || bytes.Length < 8)
        {
            result.Error = "archive is empty";
            return false;
        }

        try
        {
            using var ms = new MemoryStream(bytes);
            using var reader = new BinaryReader(ms, Encoding.UTF8, leaveOpen: true);
            if (reader.ReadByte() != (byte)'L' || reader.ReadByte() != (byte)'2'
                || reader.ReadByte() != (byte)'M' || reader.ReadByte() != (byte)'S')
            {
                result.Error = "bad magic (expected L2MS)";
                return false;
            }

            int version = reader.ReadInt32();
            if (version != 1 && version != Version)
            {
                result.Error = "unsupported version " + version;
                return false;
            }

            result.Version = version;

            int count = reader.ReadInt32();
            if (count < 0 || count > 100_000)
            {
                result.Error = "invalid actor count " + count;
                return false;
            }

            for (int i = 0; i < count; i++)
            {
                L2MovableStaticMeshRecord record = ReadRecord(reader, version);
                result.Records.Add(record);
            }

            return true;
        }
        catch (Exception ex)
        {
            result.Error = ex.Message;
            return false;
        }
    }

    public static byte[] Write(IReadOnlyList<L2MovableStaticMeshRecord> records)
    {
        if (records == null)
            throw new ArgumentNullException(nameof(records));

        using var ms = new MemoryStream();
        using var writer = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true);
        writer.Write(Encoding.ASCII.GetBytes(Magic));
        writer.Write(Version);
        writer.Write(records.Count);
        for (int i = 0; i < records.Count; i++)
            WriteRecord(writer, records[i]);
        writer.Flush();
        return ms.ToArray();
    }

    static void WriteRecord(BinaryWriter writer, L2MovableStaticMeshRecord record)
    {
        WriteUtf8(writer, record.ActorName ?? string.Empty);
        WriteUtf8(writer, record.MeshRef ?? string.Empty);
        writer.Write(record.LocationUu.x);
        writer.Write(record.LocationUu.y);
        writer.Write(record.LocationUu.z);
        writer.Write((byte)(record.HasRotation ? 1 : 0));
        writer.Write(record.RotationUu.Pitch);
        writer.Write(record.RotationUu.Yaw);
        writer.Write(record.RotationUu.Roll);
        writer.Write(record.DrawScale);
        writer.Write((byte)(record.HasDrawScale3D ? 1 : 0));
        writer.Write(record.DrawScale3D.x);
        writer.Write(record.DrawScale3D.y);
        writer.Write(record.DrawScale3D.z);
        writer.Write(record.RotatorRate.Pitch);
        writer.Write(record.RotatorRate.Yaw);
        writer.Write(record.RotatorRate.Roll);
        writer.Write(record.RotatorMax.Pitch);
        writer.Write(record.RotatorMax.Yaw);
        writer.Write(record.RotatorMax.Roll);
        writer.Write(record.AccelRatio.PitchTime);
        writer.Write(record.AccelRatio.YawTime);
        writer.Write(record.AccelRatio.RollTime);
        writer.Write(record.PhaseOffsetSeconds);
        writer.Write(record.PrePivotUu.x);
        writer.Write(record.PrePivotUu.y);
        writer.Write(record.PrePivotUu.z);
    }

    static L2MovableStaticMeshRecord ReadRecord(BinaryReader reader, int version)
    {
        var record = new L2MovableStaticMeshRecord
        {
            ActorName = ReadUtf8(reader),
            MeshRef = ReadUtf8(reader),
            LocationUu = new UnityEngine.Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()),
            HasRotation = reader.ReadByte() != 0,
            RotationUu = new L2UeRotatorInt
            {
                Pitch = reader.ReadInt32(),
                Yaw = reader.ReadInt32(),
                Roll = reader.ReadInt32(),
            },
            DrawScale = reader.ReadSingle(),
            HasDrawScale3D = reader.ReadByte() != 0,
            DrawScale3D = new UnityEngine.Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()),
            RotatorRate = new L2UeRotatorInt
            {
                Pitch = reader.ReadInt32(),
                Yaw = reader.ReadInt32(),
                Roll = reader.ReadInt32(),
            },
            RotatorMax = new L2UeRotatorInt
            {
                Pitch = reader.ReadInt32(),
                Yaw = reader.ReadInt32(),
                Roll = reader.ReadInt32(),
            },
            AccelRatio = new L2RotatorTime
            {
                PitchTime = reader.ReadSingle(),
                YawTime = reader.ReadSingle(),
                RollTime = reader.ReadSingle(),
            },
            PhaseOffsetSeconds = reader.ReadSingle(),
            PrePivotUu = version >= 2
                ? new UnityEngine.Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle())
                : new UnityEngine.Vector3(0f, 0f, 0f),
            HasPrePivot = version >= 2,
        };
        return record;
    }

    static void WriteUtf8(BinaryWriter writer, string value)
    {
        byte[] utf8 = Encoding.UTF8.GetBytes(value ?? string.Empty);
        writer.Write(utf8.Length);
        writer.Write(utf8);
    }

    static string ReadUtf8(BinaryReader reader)
    {
        int length = reader.ReadInt32();
        if (length < 0 || length > 64_000)
            throw new InvalidDataException("utf8 length " + length);
        byte[] bytes = reader.ReadBytes(length);
        return Encoding.UTF8.GetString(bytes);
    }
}