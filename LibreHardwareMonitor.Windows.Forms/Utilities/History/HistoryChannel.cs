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
        L("CPU temperatura"), L("CPU carga"), L("CPU potência"), L("CPU clock de pico"),
        L("GPU temperatura"), "GPU Hot Spot", L("GPU carga"), L("GPU potência"), "GPU clock",
        L("VRAM usada"), L("RAM física"), "Commit charge",
        L("Disco temperatura"), L("Disco atividade"),
        L("Ventoinha mínimo"), L("Ventoinhas média"),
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

    /// <summary>
    /// False for readings no real machine gives: a drive that answers 0 °C while it wakes up, or the thousands of FPS of a
    /// loading screen. They are neither recorded nor counted, or they would become the minimum and maximum of the period.
    /// </summary>
    public static bool IsPlausible(HistoryChannel channel, float value) => channel switch
    {
        HistoryChannel.CpuTemp or HistoryChannel.GpuTemp or HistoryChannel.GpuHotSpot or HistoryChannel.DiskTemp => value is > 0 and < 150,
        HistoryChannel.Fps => value is >= 5 and <= 1000,
        HistoryChannel.OnePercentLow => value is >= 1 and <= 1000,
        _ => value >= 0
    };

    public static string Name(HistoryChannel channel) => Names[(int)channel];

    public static string Unit(HistoryChannel channel) => Units[(int)channel];

    /// <summary>Name with the unit in brackets ("CPU potência (W)"), without repeating a unit the name already says ("FPS").</summary>
    public static string Label(HistoryChannel channel)
    {
        string name = Names[(int)channel];
        string unit = Units[(int)channel];
        return name.Contains(unit, System.StringComparison.Ordinal) ? name : $"{name} ({unit})";
    }

    /// <summary>Number of decimals worth showing for the channel (temperatures and loads keep one, the rest none).</summary>
    public static int Decimals(HistoryChannel channel) => channel switch
    {
        HistoryChannel.CpuTemp or HistoryChannel.GpuTemp or HistoryChannel.GpuHotSpot or HistoryChannel.DiskTemp => 1,
        HistoryChannel.CpuLoad or HistoryChannel.GpuLoad or HistoryChannel.RamPercent or HistoryChannel.CommitPercent or HistoryChannel.DiskActivity => 1,
        HistoryChannel.CpuPower or HistoryChannel.GpuPower => 1,
        _ => 0
    };
}
