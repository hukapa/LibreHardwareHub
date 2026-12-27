// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System.Collections.Generic;
using System.Drawing;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.UI.Icons;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI.Statistics;

/// <summary>What a card says about one area: headline value, state and one plain sentence.</summary>
public sealed class AreaSummary
{
    public HistoryArea Area { get; private init; }
    public string Value { get; private init; }
    public string Caption { get; private init; }
    public string Detail { get; private init; }
    public string Message { get; private init; }
    public string State { get; private init; }
    public RuleSeverity Severity { get; private init; }
    public bool HasData { get; private init; }

    public static AreaSummary Create(HistoryAnalysis a, HistoryArea area)
    {
        HistoryChannel main = HistoryAreas.Channels(area)[0];
        ChannelProfile profile = HistoryStatistics.Profile(a.Buckets, main);
        List<HistoryProblem> problems = ProblemsOf(a, area);
        bool hasData = profile.Minutes > 0;
        RuleSeverity severity = problems.Count > 0 ? problems[0].Rule.Severity : RuleSeverity.Stable;
        return new AreaSummary
        {
            Area = area,
            HasData = hasData,
            Severity = severity,
            State = !hasData ? L("Sem dados") : severity switch { RuleSeverity.Alert => L("Alerta"), RuleSeverity.Attention => L("Atenção"), _ => "Normal" },
            Value = ChartData.Format(main, profile.Summary.Avg),
            Caption = CaptionOf(area),
            Detail = hasData ? L($"Máximo {ChartData.Format(main, profile.Summary.Max)}") : string.Empty,
            Message = problems.Count > 0 ? problems[0].Rule.Title + (problems[0].Episodes > 1 ? L($" ({problems[0].Episodes} vezes)") : string.Empty)
                : hasData ? CalmMessage(a, area, profile) : EmptyMessage(area)
        };
    }

    /// <summary>Problems of one area, worst first.</summary>
    public static List<HistoryProblem> ProblemsOf(HistoryAnalysis a, HistoryArea area) => a.Problems.FindAll(p => p.Rule.Area == area);

    public static Color ColorOf(Theme theme, RuleSeverity severity) => severity switch
    {
        RuleSeverity.Alert => theme.StateHotColor,
        RuleSeverity.Attention => theme.StateWarmColor,
        _ => theme.StateCoolColor
    };

    public static Image IconOf(HistoryArea area) => area switch
    {
        HistoryArea.Cpu => FluentIcons.ForHardware(HardwareType.Cpu),
        HistoryArea.Gpu => FluentIcons.ForHardware(HardwareType.GpuNvidia),
        HistoryArea.Memory => FluentIcons.ForHardware(HardwareType.Memory),
        HistoryArea.Disk => FluentIcons.ForHardware(HardwareType.Storage),
        HistoryArea.Fans => FluentIcons.ForSensorType(SensorType.Fan),
        _ => FluentIcons.ForHardware(HardwareType.PowerMonitor)
    };

    private static string CaptionOf(HistoryArea area) => area switch
    {
        HistoryArea.Cpu or HistoryArea.Gpu => L("temperatura média"),
        HistoryArea.Memory => L("ocupada em média"),
        HistoryArea.Disk => L("atividade média"),
        HistoryArea.Fans => L("rotação média"),
        _ => L("FPS médios")
    };

    private static string CalmMessage(HistoryAnalysis a, HistoryArea area, in ChannelProfile p)
    {
        switch (area)
        {
            case HistoryArea.Cpu:
            case HistoryArea.Gpu:
                float limit = area == HistoryArea.Cpu ? a.Limits.CpuHot : a.Limits.GpuHot;
                return p.Summary.Max < limit - 15 ? L("Fresco, com muita folga até ao limite")
                    : p.Summary.Max < limit ? L("Temperaturas dentro do normal")
                    : L("Tocou no limite por instantes, sem se manter");
            case HistoryArea.Memory:
                return p.High < 70 ? L("Com folga durante o período") : L("Bastante ocupada, mas sem esgotar");
            case HistoryArea.Disk:
                return p.High < 20 ? L("Quase sempre livre") : L("Com uso regular, sem abusos");
            case HistoryArea.Fans:
                return L("A rodar sem paragens");
            default:
                float low = a.Channels[(int)HistoryChannel.OnePercentLow].Avg;
                return L($"{ChartData.FormatMinutes(p.Minutes)} de medição{(float.IsNaN(low) ? string.Empty : L($", 1% Low médio de {low:F0} FPS"))}");
        }
    }

    private static string EmptyMessage(HistoryArea area) => area switch
    {
        HistoryArea.Games => L("Nenhum jogo em ecrã inteiro medido no período"),
        HistoryArea.Fans => L("Nenhuma ventoinha legível na motherboard"),
        _ => L("Este sensor não deu leituras no período")
    };
}
