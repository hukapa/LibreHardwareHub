// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

namespace LibreHardwareMonitor.Windows.Forms.Utilities.History;

/// <summary>
/// The vital signs kept by the history. The order is the on-disk order of the daily files: new channels are only ever
/// appended (and the schema version raised), never inserted.
/// </summary>
public enum HistoryChannel
{
    CpuTemp,
    CpuLoad,
    CpuPower,
    CpuClock,
    GpuTemp,
    GpuHotSpot,
    GpuLoad,
    GpuPower,
    GpuClock,
    VramUsedMb,
    RamPercent,
    CommitPercent,
    DiskTemp,
    DiskActivity,
    FanMinRpm,
    FanAvgRpm,
    Fps,
    OnePercentLow
}

/// <summary>Names, units and the fixed "time above" thresholds of the history channels.</summary>
public static class HistoryChannels
{
    public const int Count = 18;

    /// <summary>Thresholds of the "time above" counters, fixed when a minute is recorded (changing them never rewrites the past).</summary>
    public const float CpuTempThreshold = 80f;
    public const float GpuTempThreshold = 80f;
    public const float GpuHotSpotThreshold = 95f;

    private static readonly string[] Names =
    {
        "CPU temperatura", "CPU carga", "CPU potencia", "CPU clock pico",
        "GPU temperatura", "GPU hot spot", "GPU carga", "GPU potencia", "GPU clock",
        "VRAM usada", "RAM fisica", "Commit charge",
        "Disco temperatura", "Disco atividade",
        "Ventoinha RPM minimo", "Ventoinhas RPM medio",
        "FPS", "1% Low"
    };

    private static readonly string[] Units =
    {
        "°C", "%", "W", "MHz",
        "°C", "°C", "%", "W", "MHz",
        "MB", "%", "%",
        "°C", "%",
        "RPM", "RPM",
        "FPS", "FPS"
    };

    public static string Name(HistoryChannel channel) => Names[(int)channel];

    public static string Unit(HistoryChannel channel) => Units[(int)channel];

    /// <summary>Number of decimals worth showing for the channel (temperatures and loads keep one, the rest none).</summary>
    public static int Decimals(HistoryChannel channel) => channel switch
    {
        HistoryChannel.CpuTemp or HistoryChannel.GpuTemp or HistoryChannel.GpuHotSpot or HistoryChannel.DiskTemp => 1,
        HistoryChannel.CpuLoad or HistoryChannel.GpuLoad or HistoryChannel.RamPercent or HistoryChannel.CommitPercent or HistoryChannel.DiskActivity => 1,
        HistoryChannel.CpuPower or HistoryChannel.GpuPower => 1,
        _ => 0
    };
}
