// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Text;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.UI;

namespace LibreHardwareMonitor.Windows.Forms.Utilities.History;

/// <summary>
/// A compact Markdown report of a period (4 KB at most) to paste into an AI assistant: what the machine is, how much
/// of the period was recorded, the min/avg/max table with the time above the thresholds, what the rules found, the
/// incidents with their busiest processes (left out when process names are off) and the temperature peaks.
/// </summary>
public static class AiDiagnosticsExporter
{
    public const int MaxBytes = 4096;
    private const int MaxIncidents = 10;
    private const int MaxPeaks = 6;

    private static readonly HistoryChannel[] TableChannels =
    {
        HistoryChannel.CpuTemp, HistoryChannel.CpuLoad, HistoryChannel.CpuPower, HistoryChannel.CpuClock,
        HistoryChannel.GpuTemp, HistoryChannel.GpuHotSpot, HistoryChannel.GpuLoad, HistoryChannel.GpuPower, HistoryChannel.VramUsedMb,
        HistoryChannel.RamPercent, HistoryChannel.CommitPercent, HistoryChannel.DiskTemp, HistoryChannel.DiskActivity,
        HistoryChannel.FanMinRpm, HistoryChannel.Fps, HistoryChannel.OnePercentLow
    };

    /// <summary>"CPU; GPU; RAM" in one line, from the hardware the application detected.</summary>
    public static string DescribeHardware(IComputer computer)
    {
        IList<IHardware> hardware = computer?.Hardware;
        List<string> parts = new();
        if (SensorLookup.First(hardware, HardwareType.Cpu) is { } cpu)
            parts.Add(cpu.Name);
        if (SensorLookup.PrimaryGpu(hardware) is { } gpu)
            parts.Add(gpu.Name);

        SystemProbe.Memory(out _, out _, out ulong totalPhys);
        if (totalPhys > 0)
            parts.Add(string.Format(Loc.Culture, "{0:F0} GB RAM", totalPhys / (1024.0 * 1024.0 * 1024.0)));

        parts.Add(Environment.OSVersion.VersionString);
        return string.Join("; ", parts);
    }

    public static string Build(HistoryAnalysis analysis, string hardware, bool includeProcessNames)
    {
        // Shrinks the lists until the text fits: incidents first, then the peaks.
        for (int incidents = MaxIncidents; incidents >= 0; incidents--)
        {
            string text = Compose(analysis, hardware, includeProcessNames, incidents, incidents > 3 ? MaxPeaks : 3);
            if (Encoding.UTF8.GetByteCount(text) <= MaxBytes || incidents == 0)
                return Encoding.UTF8.GetByteCount(text) <= MaxBytes ? text : Cut(text);
        }

        return string.Empty;
    }

    private static string Compose(HistoryAnalysis a, string hardware, bool names, int maxIncidents, int maxPeaks)
    {
        StringBuilder sb = new();
        DateTime now = DateTime.Now;
        TimeSpan offset = TimeZoneInfo.Local.GetUtcOffset(now);
        sb.Append(L("# Diagnóstico de hardware (LibreHardwareHub v")).Append(AppInfo.Version).AppendLine(")");
        sb.Append(L("- Gerado: ")).Append(now.ToString("yyyy-MM-dd HH:mm", Loc.Culture)).Append(" (UTC").Append(offset < TimeSpan.Zero ? "-" : "+")
          .Append(offset.ToString(@"hh\:mm", Loc.Culture)).Append(", ").Append(TimeZoneInfo.Local.Id).AppendLine(")");
        sb.Append(L("- Período: ")).Append(a.Range.Label).Append(", ").Append(Local(a.FromUtc)).Append(L(" a ")).AppendLine(Local(a.ToUtc));
        sb.Append(L("- Cobertura: ")).Append((a.Coverage * 100).ToString("F0", Loc.Culture)).Append("% (").Append(a.RecordedMinutes).Append(L(" de ")).Append(a.PeriodMinutes)
          .Append(L(" min registados; só regista com a aplicação aberta), ")).Append(a.Gaps).AppendLine(L(" interrupções"));
        if (!string.IsNullOrEmpty(hardware))
            sb.Append("- Hardware: ").AppendLine(hardware);
        sb.Append(L("- Limites usados: CPU ")).Append(a.Limits.CpuHot.ToString("F0", Loc.Culture)).Append(" °C, GPU ").Append(a.Limits.GpuHot.ToString("F0", Loc.Culture)).AppendLine(" °C");

        sb.AppendLine().AppendLine(L("## Resumo do período")).AppendLine(L("| Métrica | Mín | Média | Máx |")).AppendLine("|---|---|---|---|");
        foreach (HistoryChannel ch in TableChannels)
        {
            ChannelSummary s = a.Channels[(int)ch];
            if (!s.HasData)
                continue;

            sb.Append("| ").Append(HistoryChannels.Label(ch)).Append(" | ")
              .Append(Num(s.Min, ch)).Append(" | ").Append(Num(s.Avg, ch)).Append(" | ").Append(Num(s.Max, ch)).AppendLine(" |");
        }

        sb.Append(L("- Tempo acima do limiar: CPU >= ")).Append(HistoryChannels.CpuTempThreshold.ToString("F0", Loc.Culture)).Append(" °C ").Append(Minutes(a.CpuAboveSeconds))
          .Append("; GPU >= ").Append(HistoryChannels.GpuTempThreshold.ToString("F0", Loc.Culture)).Append(" °C ").Append(Minutes(a.GpuAboveSeconds))
          .Append("; Hot Spot >= ").Append(HistoryChannels.GpuHotSpotThreshold.ToString("F0", Loc.Culture)).Append(" °C ").AppendLine(Minutes(a.HotSpotAboveSeconds));

        sb.AppendLine().Append(L("## Análise automática: ")).AppendLine(TelemetryRuleCatalog.Label(a.Overall));
        if (a.Problems.Count == 0)
            sb.AppendLine(L("- Nenhuma regra disparou no período."));
        foreach (HistoryProblem p in a.Problems)
        {
            sb.Append("- [").Append(TelemetryRuleCatalog.Label(p.Rule.Severity)).Append("] ").Append(p.Rule.Title).Append(". ").Append(p.Describe());
            if (names && p.Culprit != null)
                sb.Append(' ').Append(p.DescribeCulprit());
            sb.AppendLine();
        }

        AppendIncidents(sb, a.Incidents, names, maxIncidents);

        if (maxPeaks > 0 && a.Peaks.Count > 0)
        {
            sb.AppendLine().AppendLine(L("## Picos diários de temperatura"));
            List<DailyPeak> peaks = new(a.Peaks);
            peaks.Sort((x, y) => y.Value.CompareTo(x.Value));
            for (int i = 0; i < peaks.Count && i < maxPeaks; i++)
            {
                DailyPeak p = peaks[i];
                sb.Append("- ").Append(HistoryChannels.Name(p.Channel)).Append(' ').Append(p.Value.ToString("F0", Loc.Culture)).Append(L(" °C em ")).Append(Local(p.Utc));
                if (names && p.Foreground != null)
                    sb.Append(L(" (em primeiro plano: ")).Append(p.Foreground).Append(')');
                sb.AppendLine();
            }
        }

        return sb.ToString();
    }

    // Incidents of the same rule with the same busiest process are one line with a count; worst and latest first.
    private static void AppendIncidents(StringBuilder sb, List<HistoryIncident> incidents, bool names, int max)
    {
        if (incidents.Count == 0 || max == 0)
            return;

        List<(HistoryIncident Latest, int Count)> groups = new();
        Dictionary<string, int> index = new();
        for (int i = incidents.Count - 1; i >= 0; i--)
        {
            HistoryIncident incident = incidents[i];
            string key = incident.RuleId + "|" + (names && incident.Processes.Count > 0 ? incident.Processes[0].Name : string.Empty);
            if (index.TryGetValue(key, out int g))
                groups[g] = (groups[g].Latest, groups[g].Count + 1);
            else
            {
                index[key] = groups.Count;
                groups.Add((incident, 1));
            }
        }

        groups.Sort((x, y) => x.Latest.Severity != y.Latest.Severity ? y.Latest.Severity.CompareTo(x.Latest.Severity) : y.Latest.StartUtc.CompareTo(x.Latest.StartUtc));
        sb.AppendLine().Append(L("## Incidentes (")).Append(incidents.Count).AppendLine(L(" no período)"));
        for (int i = 0; i < groups.Count && i < max; i++)
        {
            (HistoryIncident inc, int count) = groups[i];
            sb.Append("- ").Append(Local(inc.StartUtc));
            sb.Append(" [").Append(TelemetryRuleCatalog.Label(inc.Severity)).Append("] ").Append(inc.Rule?.Describe(inc.Peak, inc.Seconds) ?? inc.Message);
            if (count > 1)
                sb.Append(" (x").Append(count).Append(L(", mais recente)"));

            if (names && inc.Processes.Count > 0)
            {
                sb.Append(L(". Processos: "));
                for (int p = 0; p < inc.Processes.Count; p++)
                {
                    IncidentProcess proc = inc.Processes[p];
                    sb.Append(p > 0 ? ", " : string.Empty).Append(proc.Name).Append(' ').Append(proc.Value.ToString("F1", Loc.Culture)).Append(' ').Append(proc.Unit);
                    if (proc.Count > 1)
                        sb.Append(L(" em ")).Append(proc.Count).Append(L(" processos"));
                }
            }

            if (names && inc.Foreground != null)
                sb.Append(L(". Em primeiro plano: ")).Append(inc.Foreground);
            sb.AppendLine();
        }
    }

    private static string Num(float value, HistoryChannel ch) => float.IsNaN(value) ? "-" : value.ToString("F" + HistoryChannels.Decimals(ch), Loc.Culture);

    private static string Minutes(long seconds) => seconds < 60 ? $"{seconds} s" : $"{seconds / 60} min";

    private static string Local(DateTime utc) => utc.ToLocalTime().ToString("dd/MM HH:mm", Loc.Culture);

    private static string Cut(string text)
    {
        while (Encoding.UTF8.GetByteCount(text) > MaxBytes - 16)
            text = text[..(text.LastIndexOf('\n', text.Length - 2) + 1)];

        return L($"{text}(cortado)\n");
    }
}
