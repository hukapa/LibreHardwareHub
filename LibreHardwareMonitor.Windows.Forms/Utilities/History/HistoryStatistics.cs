// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;

namespace LibreHardwareMonitor.Windows.Forms.Utilities.History;

/// <summary>One local day of a channel; the averages are NaN when nothing was recorded.</summary>
public readonly record struct DayRange(DateTime Day, int Minutes, float Min, float Low, float Avg, float High, float Max)
{
    public bool HasData => Minutes > 0;
}

/// <summary>One slice of a timeline; NaN when nothing was recorded in it.</summary>
public readonly record struct TimeSlice(DateTime Utc, float Min, float Avg, float Max)
{
    public bool HasData => !float.IsNaN(Avg);
}

/// <summary>Whole-period figures of a channel: the usual range (80 % of the minutes) and where the maximum happened.</summary>
public readonly record struct ChannelProfile(ChannelSummary Summary, float Low, float High, DateTime MaxUtc, string MaxForeground, int Minutes);

/// <summary>Minutes a channel spent between two values.</summary>
public readonly record struct ValueBand(float From, float To, int Minutes);

/// <summary>Turns the recorded minutes into what the charts draw. Everything here runs once per load, never while painting.</summary>
public static class HistoryStatistics
{
    /// <summary>One entry per local day of the period, including the days without data.</summary>
    public static List<DayRange> Days(HistoryAnalysis analysis, HistoryChannel channel)
    {
        Dictionary<DateTime, List<HistoryBucket>> byDay = new();
        foreach (HistoryBucket b in analysis.Buckets)
        {
            if (float.IsNaN(b.Avg(channel)))
                continue;

            DateTime day = b.Utc.ToLocalTime().Date;
            if (!byDay.TryGetValue(day, out List<HistoryBucket> list))
                byDay[day] = list = new List<HistoryBucket>();
            list.Add(b);
        }

        // N periods of 24 h touch N + 1 calendar days; the oldest one is only kept when it has data.
        List<DayRange> days = new();
        DateTime last = analysis.ToUtc.ToLocalTime().Date;
        for (DateTime day = analysis.FromUtc.ToLocalTime().Date; day <= last; day = day.AddDays(1))
        {
            if (byDay.TryGetValue(day, out List<HistoryBucket> list))
            {
                ChannelProfile p = Profile(list, channel);
                days.Add(new DayRange(day, list.Count, p.Summary.Min, p.Low, p.Summary.Avg, p.High, p.Summary.Max));
            }
            else if (days.Count > 0 || day > analysis.FromUtc.ToLocalTime().Date)
            {
                days.Add(new DayRange(day, 0, float.NaN, float.NaN, float.NaN, float.NaN, float.NaN));
            }
        }

        return days;
    }

    /// <summary>
    /// The recorded part of the period in at most <paramref name="points" /> equal slices. It starts at the first
    /// recorded minute, so the hours before the computer was turned on do not squeeze the chart.
    /// </summary>
    public static List<TimeSlice> Timeline(HistoryAnalysis analysis, HistoryChannel channel, int points)
    {
        List<TimeSlice> slices = new();
        if (analysis.Buckets.Count == 0)
            return slices;

        long first = analysis.Buckets[0].MinuteUnix;
        long minutes = ((analysis.Buckets[^1].MinuteUnix - first) / 60) + 1;
        long step = Math.Max(1, (minutes + points - 1) / points);
        int count = (int)((minutes + step - 1) / step);
        float[] min = new float[count];
        float[] max = new float[count];
        double[] sum = new double[count];
        int[] n = new int[count];
        foreach (HistoryBucket b in analysis.Buckets)
        {
            if (float.IsNaN(b.Avg(channel)))
                continue;

            int i = (int)((b.MinuteUnix - first) / 60 / step);
            min[i] = n[i] == 0 ? b.Min(channel) : Math.Min(min[i], b.Min(channel));
            max[i] = n[i] == 0 ? b.Max(channel) : Math.Max(max[i], b.Max(channel));
            sum[i] += b.Avg(channel);
            n[i]++;
        }

        for (int i = 0; i < count; i++)
        {
            DateTime utc = DateTimeOffset.FromUnixTimeSeconds(first + (i * step * 60)).UtcDateTime;
            slices.Add(n[i] == 0 ? new TimeSlice(utc, float.NaN, float.NaN, float.NaN) : new TimeSlice(utc, min[i], (float)(sum[i] / n[i]), max[i]));
        }

        return slices;
    }

    public static ChannelProfile Profile(List<HistoryBucket> buckets, HistoryChannel channel)
    {
        List<float> averages = new(buckets.Count);
        float min = float.NaN, max = float.NaN;
        double sum = 0;
        long weight = 0;
        HistoryBucket top = null;
        foreach (HistoryBucket b in buckets)
        {
            float avg = b.Avg(channel);
            if (float.IsNaN(avg))
                continue;

            averages.Add(avg);
            int samples = Math.Max(1, b.SampleCount);
            sum += avg * samples;
            weight += samples;
            if (float.IsNaN(min) || b.Min(channel) < min)
                min = b.Min(channel);
            if (top == null || b.Max(channel) > max)
            {
                max = b.Max(channel);
                top = b;
            }
        }

        if (top == null)
            return new ChannelProfile(new ChannelSummary(float.NaN, float.NaN, float.NaN), float.NaN, float.NaN, default, null, 0);

        averages.Sort();
        return new ChannelProfile(new ChannelSummary(min, (float)(sum / weight), max),
            averages[(int)(0.1 * (averages.Count - 1))], averages[(int)(0.9 * (averages.Count - 1))], top.Utc, top.Foreground, averages.Count);
    }

    /// <summary>How long the channel stayed in each of up to eight round bands between its lowest and highest minute.</summary>
    public static List<ValueBand> Distribution(HistoryAnalysis analysis, HistoryChannel channel)
    {
        List<ValueBand> bands = new();
        float low = float.NaN, high = float.NaN;
        foreach (HistoryBucket b in analysis.Buckets)
        {
            float v = b.Avg(channel);
            if (float.IsNaN(v))
                continue;

            low = float.IsNaN(low) ? v : Math.Min(low, v);
            high = float.IsNaN(high) ? v : Math.Max(high, v);
        }

        if (float.IsNaN(low))
            return bands;

        float step = NiceStep((high - low) / 7);
        float start = (float)Math.Floor(low / step) * step;
        int[] minutes = new int[(int)Math.Floor((high - start) / step) + 1];
        foreach (HistoryBucket b in analysis.Buckets)
        {
            float v = b.Avg(channel);
            if (!float.IsNaN(v))
                minutes[Math.Clamp((int)((v - start) / step), 0, minutes.Length - 1)]++;
        }

        for (int i = 0; i < minutes.Length; i++)
            bands.Add(new ValueBand(start + (i * step), start + ((i + 1) * step), minutes[i]));

        return bands;
    }

    /// <summary>The 1, 2 or 5 times a power of ten at or above <paramref name="raw" /> (never below 1).</summary>
    public static float NiceStep(float raw)
    {
        if (!(raw > 1))
            return 1;

        float power = (float)Math.Pow(10, Math.Floor(Math.Log10(raw)));
        float unit = raw / power;
        return power * (unit <= 1 ? 1 : unit <= 2 ? 2 : unit <= 5 ? 5 : 10);
    }
}
