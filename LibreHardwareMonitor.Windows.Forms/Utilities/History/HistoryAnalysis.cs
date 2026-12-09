// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;

namespace LibreHardwareMonitor.Windows.Forms.Utilities.History;

public enum HistoryPeriod
{
    LastHour,
    Today,
    Days7,
    Days14,
    Days30
}

/// <summary>Min, average (weighted by samples) and max of one channel over a period; NaN when it had no reading.</summary>
public readonly record struct ChannelSummary(float Min, float Avg, float Max)
{
    public bool HasData => !float.IsNaN(Avg);
}

/// <summary>What the rule catalog found over the recorded minutes: one line per rule that matched.</summary>
public sealed class HistoryFinding
{
    public TelemetryRule Rule { get; init; }
    public int Episodes { get; set; }
    public double Seconds { get; set; }
    public float Peak { get; set; } = float.NaN;
    public DateTime LastUtc { get; set; }

    public string Describe() =>
        $"{Rule.Title}: {Episodes} {(Episodes == 1 ? "episódio" : "episódios")}, {TelemetryRule.FormatDuration(Seconds)} no total" +
        (float.IsNaN(Peak) ? string.Empty : $", {(Rule.LowerIsWorse ? "mínimo" : "pico")} {Peak:F0} {Rule.Unit}");
}

/// <summary>Highest temperature of one component on one local day, with the application in front at that minute.</summary>
public readonly record struct DailyPeak(HistoryChannel Channel, float Value, DateTime Utc, string Foreground);

/// <summary>
/// Everything the statistics page and the AI export show for a period, computed once from the recorded minutes and the
/// incidents: coverage and gaps, the per-channel summary, time above the thresholds, the findings of the same rule
/// catalog that runs live, and the daily temperature peaks. Built off the UI thread.
/// </summary>
public sealed class HistoryAnalysis
{
    private static readonly HistoryChannel[] PeakChannels = { HistoryChannel.CpuTemp, HistoryChannel.GpuTemp, HistoryChannel.GpuHotSpot };

    private HistoryAnalysis()
    {
    }

    public HistoryPeriod Period { get; private init; }
    public DateTime FromUtc { get; private init; }
    public DateTime ToUtc { get; private init; }
    public HistoryLimits Limits { get; private init; }
    public List<HistoryBucket> Buckets { get; private init; }
    public List<HistoryIncident> Incidents { get; private init; }
    public int RecordedMinutes => Buckets.Count;
    public int PeriodMinutes => (int)Math.Max(1, (ToUtc - FromUtc).TotalMinutes);
    public double Coverage => Math.Min(1.0, RecordedMinutes / (double)PeriodMinutes);

    /// <summary>Interruptions inside the period: application closed, computer asleep or a missing minute.</summary>
    public int Gaps { get; private set; }

    public ChannelSummary[] Channels { get; } = new ChannelSummary[HistoryChannels.Count];
    public long CpuAboveSeconds { get; private set; }
    public long GpuAboveSeconds { get; private set; }
    public long HotSpotAboveSeconds { get; private set; }
    public List<HistoryFinding> Findings { get; } = new();
    public List<DailyPeak> Peaks { get; } = new();

    /// <summary>Worst severity among the findings and the incidents of the period.</summary>
    public RuleSeverity Overall { get; private set; }

    public bool IsEmpty => Buckets.Count == 0;

    /// <summary>Start of a period, in UTC, for "now" (today starts at local midnight).</summary>
    public static DateTime PeriodStart(HistoryPeriod period, DateTime nowUtc) => period switch
    {
        HistoryPeriod.LastHour => nowUtc.AddHours(-1),
        HistoryPeriod.Today => nowUtc.ToLocalTime().Date.ToUniversalTime(),
        HistoryPeriod.Days7 => nowUtc.AddDays(-7),
        HistoryPeriod.Days14 => nowUtc.AddDays(-14),
        _ => nowUtc.AddDays(-30)
    };

    public static int PeriodDays(HistoryPeriod period) => period switch
    {
        HistoryPeriod.Days7 => 7,
        HistoryPeriod.Days14 => 14,
        HistoryPeriod.Days30 => 30,
        _ => 1
    };

    public static string PeriodLabel(HistoryPeriod period) => period switch
    {
        HistoryPeriod.LastHour => "Última hora",
        HistoryPeriod.Today => "Hoje",
        HistoryPeriod.Days7 => "Últimos 7 dias",
        HistoryPeriod.Days14 => "Últimos 14 dias",
        _ => "Últimos 30 dias"
    };

    /// <summary>Reads the period from the recorder and analyses it.</summary>
    public static HistoryAnalysis Load(TelemetryHistoryService history, HistoryPeriod period, DateTime nowUtc)
    {
        DateTime from = PeriodStart(period, nowUtc);
        List<HistoryBucket> buckets = history.Read(from, nowUtc, out HistoryLimits limits);
        List<HistoryIncident> incidents = history.ReadIncidents(from, nowUtc);
        return Build(period, from, nowUtc, buckets, incidents, limits);
    }

    public static HistoryAnalysis Build(HistoryPeriod period, DateTime fromUtc, DateTime toUtc, List<HistoryBucket> buckets, List<HistoryIncident> incidents, HistoryLimits limits)
    {
        buckets.Sort((a, b) => a.MinuteUnix.CompareTo(b.MinuteUnix));
        incidents.Sort((a, b) => a.StartUtc.CompareTo(b.StartUtc));
        HistoryAnalysis analysis = new()
        {
            Period = period,
            FromUtc = fromUtc,
            ToUtc = toUtc,
            Limits = limits,
            Buckets = buckets,
            Incidents = incidents
        };

        analysis.Summarize();
        analysis.RunRules();
        analysis.FindPeaks();
        foreach (HistoryIncident incident in incidents)
        {
            if (incident.Severity > analysis.Overall)
                analysis.Overall = incident.Severity;
        }

        return analysis;
    }

    /// <summary>
    /// Averages of a channel in <paramref name="points" /> equal slices of the period; NaN where nothing was recorded, so
    /// a chart shows the gaps instead of joining across them.
    /// </summary>
    public float[] Series(HistoryChannel channel, int points)
    {
        float[] series = new float[points];
        double[] sum = new double[points];
        int[] count = new int[points];
        long from = new DateTimeOffset(FromUtc, TimeSpan.Zero).ToUnixTimeSeconds();
        double span = Math.Max(60, (ToUtc - FromUtc).TotalSeconds);
        foreach (HistoryBucket b in Buckets)
        {
            float v = b.Avg(channel);
            if (float.IsNaN(v))
                continue;

            int slot = (int)((b.MinuteUnix - from) / span * points);
            if (slot < 0 || slot >= points)
                continue;

            sum[slot] += v;
            count[slot]++;
        }

        for (int i = 0; i < points; i++)
            series[i] = count[i] > 0 ? (float)(sum[i] / count[i]) : float.NaN;

        return series;
    }

    private void Summarize()
    {
        float[] min = new float[HistoryChannels.Count];
        float[] max = new float[HistoryChannels.Count];
        double[] sum = new double[HistoryChannels.Count];
        long[] weight = new long[HistoryChannels.Count];
        Array.Fill(min, float.NaN);
        Array.Fill(max, float.NaN);

        long previous = long.MinValue;
        foreach (HistoryBucket b in Buckets)
        {
            if (previous != long.MinValue && (b.MinuteUnix - previous > 60 || (b.Flags & (HistoryFlags.Start | HistoryFlags.Resume)) != 0))
                Gaps++;
            previous = b.MinuteUnix;

            CpuAboveSeconds += b.CpuAboveSeconds;
            GpuAboveSeconds += b.GpuAboveSeconds;
            HotSpotAboveSeconds += b.HotSpotAboveSeconds;

            for (int c = 0; c < HistoryChannels.Count; c++)
            {
                HistoryChannel ch = (HistoryChannel)c;
                float lo = b.Min(ch), avg = b.Avg(ch), hi = b.Max(ch);
                if (float.IsNaN(avg))
                    continue;

                if (float.IsNaN(min[c]) || lo < min[c])
                    min[c] = lo;
                if (float.IsNaN(max[c]) || hi > max[c])
                    max[c] = hi;

                int samples = Math.Max(1, b.SampleCount);
                sum[c] += avg * samples;
                weight[c] += samples;
            }
        }

        for (int c = 0; c < HistoryChannels.Count; c++)
            Channels[c] = new ChannelSummary(min[c], weight[c] > 0 ? (float)(sum[c] / weight[c]) : float.NaN, max[c]);
    }

    // The live catalog replayed over the minutes (one step per minute, its averages, 60 seconds), reset at every gap.
    private void RunRules()
    {
        RuleEvaluator evaluator = new();
        List<RuleEvent> events = new();
        Dictionary<TelemetryRule, HistoryFinding> findings = new();
        float[] values = new float[HistoryChannels.Count];
        long previous = long.MinValue;

        foreach (HistoryBucket b in Buckets)
        {
            if (previous != long.MinValue && (b.MinuteUnix - previous > 60 || (b.Flags & (HistoryFlags.Start | HistoryFlags.Resume)) != 0))
            {
                evaluator.Reset(events);
                Collect(events, findings, DateTimeOffset.FromUnixTimeSeconds(previous).UtcDateTime);
            }

            previous = b.MinuteUnix;
            for (int c = 0; c < values.Length; c++)
                values[c] = b.Avg((HistoryChannel)c);

            bool fullscreen = (b.Flags & HistoryFlags.Fullscreen) != 0;
            evaluator.Evaluate(new RuleInput(values, 60, (uint)Math.Max(0, b.MinIdleSeconds), fullscreen, Limits), events);
            Collect(events, findings, b.Utc);
        }

        evaluator.Reset(events);
        if (previous != long.MinValue)
            Collect(events, findings, DateTimeOffset.FromUnixTimeSeconds(previous).UtcDateTime);

        foreach (HistoryFinding finding in findings.Values)
        {
            Findings.Add(finding);
            if (finding.Rule.Severity > Overall)
                Overall = finding.Rule.Severity;
        }

        Findings.Sort((a, b) => b.Rule.Severity != a.Rule.Severity ? b.Rule.Severity.CompareTo(a.Rule.Severity) : b.Seconds.CompareTo(a.Seconds));
    }

    private static void Collect(List<RuleEvent> events, Dictionary<TelemetryRule, HistoryFinding> findings, DateTime utc)
    {
        foreach (RuleEvent e in events)
        {
            if (e.Kind != RuleEventKind.Ended)
                continue;

            if (!findings.TryGetValue(e.Rule, out HistoryFinding finding))
                findings[e.Rule] = finding = new HistoryFinding { Rule = e.Rule };

            finding.Episodes++;
            finding.Seconds += e.Seconds;
            finding.LastUtc = utc;
            if (!float.IsNaN(e.Peak) && (float.IsNaN(finding.Peak) || (e.Rule.LowerIsWorse ? e.Peak < finding.Peak : e.Peak > finding.Peak)))
                finding.Peak = e.Peak;
        }
    }

    // Highest value of each temperature per local day.
    private void FindPeaks()
    {
        Dictionary<(DateTime, HistoryChannel), DailyPeak> best = new();
        foreach (HistoryBucket b in Buckets)
        {
            DateTime day = b.Utc.ToLocalTime().Date;
            foreach (HistoryChannel ch in PeakChannels)
            {
                float v = b.Max(ch);
                if (float.IsNaN(v))
                    continue;

                if (!best.TryGetValue((day, ch), out DailyPeak current) || v > current.Value)
                    best[(day, ch)] = new DailyPeak(ch, v, b.Utc, b.Foreground);
            }
        }

        Peaks.AddRange(best.Values);
        Peaks.Sort((a, b) => b.Utc.CompareTo(a.Utc));
    }
}
