// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI.Statistics;

/// <summary>One label of the horizontal axis: its position (0 to 1) and text.</summary>
public readonly record struct AxisLabel(double Position, string Text);

/// <summary>
/// What a history chart draws, worked out once: one column per day when the period covers several days, a line over time
/// when it covers one. The recorded share of a long period is small, so a line over days would only be loose fragments.
/// </summary>
public sealed class ChartData
{
    private const int TimelinePoints = 240;
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-PT");
    private static readonly int[] MinuteSteps = { 1, 2, 5, 10, 15, 30, 60, 120, 180, 240, 360 };

    private ChartData(HistoryChannel channel) => Channel = channel;

    public HistoryChannel Channel { get; }

    /// <summary>One entry per day; null for a timeline.</summary>
    public List<DayRange> Days { get; private init; }

    /// <summary>Consecutive slices of one day or less; null for daily columns.</summary>
    public List<TimeSlice> Slices { get; private init; }

    public int Count => Days?.Count ?? Slices.Count;
    public bool HasData { get; private set; }
    public float AxisMin { get; private set; }
    public float AxisMax { get; private set; } = 1;
    public float AxisStep { get; private set; } = 1;
    public List<AxisLabel> TimeLabels { get; } = new();

    /// <summary>Value worth marking with a line (thermal threshold, memory alert); NaN when the channel has none.</summary>
    public float Limit { get; private init; } = float.NaN;

    public static ChartData Create(HistoryAnalysis analysis, HistoryChannel channel)
    {
        ChartData data = analysis.IsDaily
            ? new ChartData(channel) { Days = HistoryStatistics.Days(analysis, channel), Limit = LimitOf(channel) }
            : new ChartData(channel) { Slices = HistoryStatistics.Timeline(analysis, channel, TimelinePoints), Limit = LimitOf(channel) };
        data.FitAxis();
        data.LabelTime();
        return data;
    }

    public static float LimitOf(HistoryChannel channel) => channel switch
    {
        HistoryChannel.CpuTemp => HistoryChannels.CpuTempThreshold,
        HistoryChannel.GpuTemp => HistoryChannels.GpuTempThreshold,
        HistoryChannel.GpuHotSpot => HistoryChannels.GpuHotSpotThreshold,
        HistoryChannel.CommitPercent => 90,
        _ => float.NaN
    };

    /// <summary>"58 °C", "5,3 GHz", "1,7 GB": the value as people say it.</summary>
    public static string Format(HistoryChannel channel, float value)
    {
        if (float.IsNaN(value))
            return "-";

        return channel switch
        {
            HistoryChannel.CpuClock or HistoryChannel.GpuClock => string.Format(Pt, "{0:F1} GHz", value / 1000),
            HistoryChannel.VramUsedMb => string.Format(Pt, "{0:F1} GB", value / 1024),
            HistoryChannel.FanAvgRpm or HistoryChannel.FanMinRpm => string.Format(Pt, "{0:N0} RPM", value),
            HistoryChannel.DiskActivity when value is > 0 and < 10 => string.Format(Pt, "{0:F1} %", value),
            _ => string.Format(Pt, "{0:F0} {1}", value, HistoryChannels.Unit(channel))
        };
    }

    /// <summary>"40 a 50 °C": the unit is only said once.</summary>
    public static string FormatRange(HistoryChannel channel, float from, float to)
    {
        string first = Format(channel, from);
        int space = first.LastIndexOf(' ');
        return $"{(space > 0 ? first[..space] : first)} a {Format(channel, to)}";
    }

    /// <summary>"8 h 20 min" for a number of recorded minutes.</summary>
    public static string FormatMinutes(int minutes) => minutes < 60 ? $"{minutes} min" : $"{minutes / 60} h {minutes % 60:00} min";

    private void FitAxis()
    {
        float low = float.NaN, high = float.NaN;
        for (int i = 0; i < Count; i++)
        {
            (float min, float max) = Days != null ? (Days[i].Low, Days[i].Max) : (Slices[i].Min, Slices[i].Max);
            if (float.IsNaN(max))
                continue;

            low = float.IsNaN(low) ? min : Math.Min(low, min);
            high = float.IsNaN(high) ? max : Math.Max(high, max);
        }

        HasData = !float.IsNaN(high);
        if (!HasData)
            return;

        // Percentages keep the whole scale, so 10 % looks like 10 %. Everything but temperatures starts at zero.
        string unit = HistoryChannels.Unit(Channel);
        if (unit == "%")
        {
            (AxisMin, AxisMax, AxisStep) = (0, 100, 25);
            return;
        }

        if (unit != "°C")
            low = 0;

        // Gigabytes and gigahertz are stored in thousands: the step follows the unit that is shown.
        float scale = Channel == HistoryChannel.VramUsedMb ? 1024 : Channel is HistoryChannel.CpuClock or HistoryChannel.GpuClock ? 1000 : 1;
        AxisStep = scale > 1 ? Math.Max(0.5f, (float)Math.Ceiling((high - low) / scale / 4 * 2) / 2) * scale : HistoryStatistics.NiceStep((high - low) / 4);
        AxisMin = (float)Math.Floor(low / AxisStep) * AxisStep;
        AxisMax = Math.Max(AxisMin + AxisStep, (float)Math.Ceiling(high / AxisStep) * AxisStep);
    }

    private void LabelTime()
    {
        if (Count == 0)
            return;

        if (Days != null)
        {
            for (int i = 0; i < Days.Count; i++)
                TimeLabels.Add(new AxisLabel((i + 0.5) / Days.Count, Days[i].Day.ToString("dd/MM", Pt)));
            return;
        }

        // Round local hours, about six of them.
        DateTime first = Slices[0].Utc.ToLocalTime();
        double sliceMinutes = Slices.Count > 1 ? (Slices[1].Utc - Slices[0].Utc).TotalMinutes : 1;
        double total = sliceMinutes * Slices.Count;
        int step = MinuteSteps[^1];
        foreach (int candidate in MinuteSteps)
        {
            if (total / candidate <= 7)
            {
                step = candidate;
                break;
            }
        }

        int minuteOfDay = (first.Hour * 60) + first.Minute;
        for (int m = (minuteOfDay + step - 1) / step * step; m <= minuteOfDay + total; m += step)
            TimeLabels.Add(new AxisLabel((m - minuteOfDay) / total, first.Date.AddMinutes(m).ToString("HH:mm", Pt)));
    }
}
