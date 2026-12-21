// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Buffers.Binary;

namespace LibreHardwareMonitor.Windows.Forms.Utilities.History;

/// <summary>Markers of a one-minute bucket.</summary>
[Flags]
public enum HistoryFlags : ushort
{
    None = 0,

    /// <summary>First minute after the application (or the history) started: the minute before it is a gap.</summary>
    Start = 1,

    /// <summary>The computer went to sleep during this minute.</summary>
    Suspend = 2,

    /// <summary>First minute after the computer woke up.</summary>
    Resume = 4,

    OnAcPower = 8,
    OnBattery = 16,

    /// <summary>A full-screen window (game, video, presentation) was in front during the minute.</summary>
    Fullscreen = 32
}

/// <summary>Thermal limits written in the header of a daily file: the values the rules used while that day was recorded.</summary>
public readonly struct HistoryLimits
{
    public HistoryLimits(float cpuHot, float gpuHot)
    {
        CpuHot = cpuHot;
        GpuHot = gpuHot;
    }

    /// <summary>CPU temperature treated as "near the limit" (TjMax minus a margin, or 85 °C).</summary>
    public float CpuHot { get; }

    /// <summary>GPU core temperature treated as "near the limit".</summary>
    public float GpuHot { get; }

    public static HistoryLimits Default => new(85f, 83f);
}

/// <summary>One minute of history as read back from disk.</summary>
public sealed class HistoryBucket
{
    public long MinuteUnix { get; init; }
    public int SampleCount { get; init; }
    public HistoryFlags Flags { get; init; }
    public int MinIdleSeconds { get; init; }
    public int CpuAboveSeconds { get; init; }
    public int GpuAboveSeconds { get; init; }
    public int HotSpotAboveSeconds { get; init; }

    /// <summary>Executable most often in front during the minute; null when unknown or not recorded.</summary>
    public string Foreground { get; init; }

    /// <summary>Min, average and max of every channel (3 per channel); NaN when the channel had no reading.</summary>
    public float[] Stats { get; init; }

    public DateTime Utc => DateTimeOffset.FromUnixTimeSeconds(MinuteUnix).UtcDateTime;

    public float Min(HistoryChannel channel) => Stats[(int)channel * 3];
    public float Avg(HistoryChannel channel) => Stats[((int)channel * 3) + 1];
    public float Max(HistoryChannel channel) => Stats[((int)channel * 3) + 2];

    /// <summary>Forgets the channels of this minute that hold a reading no real machine gives (recorded by older versions).</summary>
    public void DropImplausible()
    {
        for (int c = 0; c < HistoryChannels.Count; c++)
        {
            HistoryChannel channel = (HistoryChannel)c;
            if (!HistoryChannels.IsPlausible(channel, Min(channel)) || !HistoryChannels.IsPlausible(channel, Max(channel)))
                Stats.AsSpan(c * 3, 3).Fill(float.NaN);
        }
    }
}

/// <summary>
/// Layout of the daily files (little-endian, fixed size records, append only). Header of 64 bytes, then one 240-byte
/// record per minute. A file cut short by a crash or a power loss only loses its incomplete last record.
/// </summary>
public static class HistoryFormat
{
    public const uint Magic = 0x4248484C; // "LHHB"
    public const ushort Version = 1;
    public const int HeaderSize = 64;
    public const int RecordFixedSize = 24;
    public const int RecordSize = RecordFixedSize + (HistoryChannels.Count * 3 * sizeof(float));
    public const ushort NoForeground = ushort.MaxValue;

    // Record layout.
    private const int OffMinute = 0;
    private const int OffSamples = 8;
    private const int OffFlags = 10;
    private const int OffForeground = 12;
    private const int OffIdle = 14;
    private const int OffCpuAbove = 16;
    private const int OffGpuAbove = 18;
    private const int OffHotSpotAbove = 20;

    public static void WriteHeader(Span<byte> header, long dayStartUnix, HistoryLimits limits)
    {
        header.Clear();
        BinaryPrimitives.WriteUInt32LittleEndian(header, Magic);
        BinaryPrimitives.WriteUInt16LittleEndian(header[4..], Version);
        BinaryPrimitives.WriteUInt16LittleEndian(header[6..], HeaderSize);
        BinaryPrimitives.WriteUInt16LittleEndian(header[8..], RecordSize);
        BinaryPrimitives.WriteUInt16LittleEndian(header[10..], HistoryChannels.Count);
        BinaryPrimitives.WriteSingleLittleEndian(header[12..], limits.CpuHot);
        BinaryPrimitives.WriteSingleLittleEndian(header[16..], limits.GpuHot);
        BinaryPrimitives.WriteSingleLittleEndian(header[20..], HistoryChannels.CpuTempThreshold);
        BinaryPrimitives.WriteSingleLittleEndian(header[24..], HistoryChannels.GpuTempThreshold);
        BinaryPrimitives.WriteSingleLittleEndian(header[28..], HistoryChannels.GpuHotSpotThreshold);
        BinaryPrimitives.WriteInt64LittleEndian(header[32..], dayStartUnix);
    }

    /// <summary>True when the header belongs to this format and version; the limits it was recorded with are returned.</summary>
    public static bool TryReadHeader(ReadOnlySpan<byte> header, out HistoryLimits limits)
    {
        limits = HistoryLimits.Default;
        if (header.Length < HeaderSize ||
            BinaryPrimitives.ReadUInt32LittleEndian(header) != Magic ||
            BinaryPrimitives.ReadUInt16LittleEndian(header[4..]) != Version ||
            BinaryPrimitives.ReadUInt16LittleEndian(header[8..]) != RecordSize ||
            BinaryPrimitives.ReadUInt16LittleEndian(header[10..]) != HistoryChannels.Count)
        {
            return false;
        }

        limits = new HistoryLimits(BinaryPrimitives.ReadSingleLittleEndian(header[12..]), BinaryPrimitives.ReadSingleLittleEndian(header[16..]));
        return true;
    }

    public static void WriteRecord(Span<byte> record, long minuteUnix, int samples, HistoryFlags flags, ushort foreground, int minIdleSeconds,
                                   int cpuAbove, int gpuAbove, int hotSpotAbove, ReadOnlySpan<float> stats)
    {
        record[..RecordSize].Clear();
        BinaryPrimitives.WriteInt64LittleEndian(record[OffMinute..], minuteUnix);
        BinaryPrimitives.WriteUInt16LittleEndian(record[OffSamples..], ClampU16(samples));
        BinaryPrimitives.WriteUInt16LittleEndian(record[OffFlags..], (ushort)flags);
        BinaryPrimitives.WriteUInt16LittleEndian(record[OffForeground..], foreground);
        BinaryPrimitives.WriteUInt16LittleEndian(record[OffIdle..], ClampU16(minIdleSeconds));
        BinaryPrimitives.WriteUInt16LittleEndian(record[OffCpuAbove..], ClampU16(cpuAbove));
        BinaryPrimitives.WriteUInt16LittleEndian(record[OffGpuAbove..], ClampU16(gpuAbove));
        BinaryPrimitives.WriteUInt16LittleEndian(record[OffHotSpotAbove..], ClampU16(hotSpotAbove));

        for (int i = 0; i < HistoryChannels.Count * 3; i++)
            BinaryPrimitives.WriteSingleLittleEndian(record[(RecordFixedSize + (i * sizeof(float)))..], stats[i]);
    }

    public static HistoryBucket ReadRecord(ReadOnlySpan<byte> record, string[] names)
    {
        float[] stats = new float[HistoryChannels.Count * 3];
        for (int i = 0; i < stats.Length; i++)
            stats[i] = BinaryPrimitives.ReadSingleLittleEndian(record[(RecordFixedSize + (i * sizeof(float)))..]);

        ushort foreground = BinaryPrimitives.ReadUInt16LittleEndian(record[OffForeground..]);
        return new HistoryBucket
        {
            MinuteUnix = BinaryPrimitives.ReadInt64LittleEndian(record[OffMinute..]),
            SampleCount = BinaryPrimitives.ReadUInt16LittleEndian(record[OffSamples..]),
            Flags = (HistoryFlags)BinaryPrimitives.ReadUInt16LittleEndian(record[OffFlags..]),
            Foreground = names != null && foreground < names.Length ? names[foreground] : null,
            MinIdleSeconds = BinaryPrimitives.ReadUInt16LittleEndian(record[OffIdle..]),
            CpuAboveSeconds = BinaryPrimitives.ReadUInt16LittleEndian(record[OffCpuAbove..]),
            GpuAboveSeconds = BinaryPrimitives.ReadUInt16LittleEndian(record[OffGpuAbove..]),
            HotSpotAboveSeconds = BinaryPrimitives.ReadUInt16LittleEndian(record[OffHotSpotAbove..]),
            Stats = stats
        };
    }

    /// <summary>Number of complete records in a file of <paramref name="fileLength" /> bytes (an incomplete tail is ignored).</summary>
    public static long CompleteRecords(long fileLength) => fileLength <= HeaderSize ? 0 : (fileLength - HeaderSize) / RecordSize;

    private static ushort ClampU16(int value) => (ushort)Math.Clamp(value, 0, ushort.MaxValue);
}
