// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;

namespace LibreHardwareMonitor.Windows.Forms.Utilities.History;

public enum RuleSeverity
{
    Stable,
    Attention,
    Alert
}

/// <summary>What the processes of an incident are ranked by.</summary>
public enum RuleDimension
{
    Cpu,
    Memory,
    Io
}

/// <summary>
/// One evaluation step: live, a sensor sample and the seconds since the previous one; over the history, the averages of
/// one minute and 60 seconds. The reference clocks are learnt by the evaluator (NaN until known).
/// </summary>
public readonly struct RuleInput
{
    public RuleInput(float[] values, double seconds, uint idleSeconds, bool fullscreen, HistoryLimits limits)
    {
        Values = values;
        Seconds = seconds;
        IdleSeconds = idleSeconds;
        Fullscreen = fullscreen;
        Limits = limits;
        CpuReferenceClock = float.NaN;
        GpuReferenceClock = float.NaN;
    }

    public float[] Values { get; }
    public double Seconds { get; }
    public uint IdleSeconds { get; }
    public bool Fullscreen { get; }
    public HistoryLimits Limits { get; }
    public float CpuReferenceClock { get; init; }
    public float GpuReferenceClock { get; init; }

    public float this[HistoryChannel channel] => Values[(int)channel];

    /// <summary>
    /// The user is away and nothing in full screen: a game played with a gamepad does not move the idle counter, but it
    /// runs in full screen, so it never counts as "away".
    /// </summary>
    public bool UserAway => IdleSeconds >= TelemetryRuleCatalog.AwaySeconds && !Fullscreen;
}

/// <summary>
/// A condition that must hold for <see cref="SustainSeconds" /> real seconds before it becomes an incident (start), and
/// that keeps the incident open with a looser threshold (hysteresis) until it is false for a while.
/// </summary>
public sealed class TelemetryRule
{
    public string Id { get; init; }
    public string Title { get; init; }
    public RuleSeverity Severity { get; init; }
    public RuleDimension Dimension { get; init; }

    /// <summary>Component the rule is about (the card of the statistics page it shows up in).</summary>
    public HistoryArea Area { get; init; }

    public double SustainSeconds { get; init; }
    public string Unit { get; init; }

    /// <summary>True when the lowest value is the worst one (clocks, fan speed).</summary>
    public bool LowerIsWorse { get; init; }

    public Func<RuleInput, bool> Start { get; init; }
    public Func<RuleInput, bool> Stay { get; init; }

    /// <summary>The value tracked for the peak of the incident.</summary>
    public Func<RuleInput, float> Value { get; init; }

    /// <summary>What to check, in one sentence (shown in the analysis and in the AI export).</summary>
    public string Advice { get; init; }

    /// <summary>"Memória quase esgotada: chegou a 98 % e durou 13 min".</summary>
    public string Describe(float peak, double seconds) =>
        float.IsNaN(peak) ? L($"{Title} durante {FormatDuration(seconds)}") : L($"{Title}: {FormatPeak(peak)} e durou {FormatDuration(seconds)}");

    /// <summary>"chegou a 98 %" or, for clocks, "desceu a 3200 MHz".</summary>
    public string FormatPeak(float peak) => $"{(LowerIsWorse ? L("desceu a") : L("chegou a"))} {peak:F0} {Unit}";

    public static string FormatDuration(double seconds)
    {
        if (seconds < 90)
            return $"{seconds:F0} s";

        if (seconds < 3600)
            return $"{seconds / 60:F0} min";

        return $"{(int)(seconds / 3600)} h {(int)(seconds % 3600 / 60):00} min";
    }
}

/// <summary>
/// The single list of rules, used both live (incidents with processes) and over the recorded minutes (the automatic
/// analysis). Thresholds are chosen so that normal heavy use (a game at full GPU load, a compile with the user present)
/// never matches: every rule needs either a temperature near the limit or the user away.
/// </summary>
public static class TelemetryRuleCatalog
{
    /// <summary>Seconds without keyboard or mouse input after which the user counts as away.</summary>
    public const uint AwaySeconds = 30;

    /// <summary>After an incident ends the same rule stays quiet for this long, so a value hovering at the limit is one incident.</summary>
    public const double CooldownSeconds = 300;

    /// <summary>A rule that stops holding only ends after this many seconds (one missed sample does not split an incident).</summary>
    public const double ReleaseSeconds = 10;

    public static IReadOnlyList<TelemetryRule> All { get; } = new[]
    {
        new TelemetryRule
        {
            Id = "cpu_hot", Title = L("CPU demasiado quente"), Area = HistoryArea.Cpu, Severity = RuleSeverity.Alert, Dimension = RuleDimension.Cpu,
            SustainSeconds = 30, Unit = "°C",
            Start = i => i[HistoryChannel.CpuTemp] >= i.Limits.CpuHot,
            Stay = i => i[HistoryChannel.CpuTemp] >= i.Limits.CpuHot - 3,
            Value = i => i[HistoryChannel.CpuTemp],
            Advice = L("Limpar o pó do dissipador, rever a pasta térmica e subir a curva das ventoinhas na página Ventoinhas.")
        },
        new TelemetryRule
        {
            Id = "gpu_hot", Title = L("GPU demasiado quente"), Area = HistoryArea.Gpu, Severity = RuleSeverity.Alert, Dimension = RuleDimension.Cpu,
            SustainSeconds = 30, Unit = "°C",
            Start = i => i[HistoryChannel.GpuTemp] >= i.Limits.GpuHot,
            Stay = i => i[HistoryChannel.GpuTemp] >= i.Limits.GpuHot - 3,
            Value = i => i[HistoryChannel.GpuTemp],
            Advice = L("Melhorar o fluxo de ar da caixa, limpar o pó da placa e subir a curva de ventoinhas da GPU.")
        },
        new TelemetryRule
        {
            Id = "cpu_throttle", Title = L("CPU a perder velocidade por calor"), Area = HistoryArea.Cpu, Severity = RuleSeverity.Alert, Dimension = RuleDimension.Cpu,
            SustainSeconds = 20, Unit = "MHz", LowerIsWorse = true,
            Start = i => i[HistoryChannel.CpuLoad] >= 80 && i[HistoryChannel.CpuTemp] >= i.Limits.CpuHot - 5 && i[HistoryChannel.CpuClock] < i.CpuReferenceClock * 0.85f,
            Stay = i => i[HistoryChannel.CpuLoad] >= 70 && i[HistoryChannel.CpuClock] < i.CpuReferenceClock * 0.9f,
            Value = i => i[HistoryChannel.CpuClock],
            Advice = L("A CPU baixou a frequência para se proteger da temperatura. Melhorar o arrefecimento devolve o desempenho.")
        },
        new TelemetryRule
        {
            Id = "gpu_throttle", Title = L("GPU a perder velocidade por calor"), Area = HistoryArea.Gpu, Severity = RuleSeverity.Alert, Dimension = RuleDimension.Cpu,
            SustainSeconds = 20, Unit = "MHz", LowerIsWorse = true,
            Start = i => i[HistoryChannel.GpuLoad] >= 90 && i[HistoryChannel.GpuTemp] >= i.Limits.GpuHot - 5 && i[HistoryChannel.GpuClock] < i.GpuReferenceClock * 0.85f,
            Stay = i => i[HistoryChannel.GpuLoad] >= 80 && i[HistoryChannel.GpuClock] < i.GpuReferenceClock * 0.9f,
            Value = i => i[HistoryChannel.GpuClock],
            Advice = L("A GPU baixou a frequência para se proteger da temperatura. Melhorar o arrefecimento devolve o desempenho.")
        },
        new TelemetryRule
        {
            Id = "hotspot_delta", Title = L("Hot Spot da GPU muito acima do núcleo"), Area = HistoryArea.Gpu, Severity = RuleSeverity.Attention, Dimension = RuleDimension.Cpu,
            SustainSeconds = 60, Unit = "°C",
            Start = i => i[HistoryChannel.GpuLoad] >= 70 && i[HistoryChannel.GpuHotSpot] - i[HistoryChannel.GpuTemp] >= 30,
            Stay = i => i[HistoryChannel.GpuLoad] >= 60 && i[HistoryChannel.GpuHotSpot] - i[HistoryChannel.GpuTemp] >= 25,
            Value = i => i[HistoryChannel.GpuHotSpot] - i[HistoryChannel.GpuTemp],
            Advice = L("Uma diferença acima de 25-30 °C sob carga costuma indicar pasta térmica seca ou dissipador mal assente.")
        },
        new TelemetryRule
        {
            Id = "idle_cpu", Title = L("CPU a trabalhar sem ninguém ao PC"), Area = HistoryArea.Cpu, Severity = RuleSeverity.Attention, Dimension = RuleDimension.Cpu,
            SustainSeconds = 120, Unit = "%",
            Start = i => i.UserAway && i[HistoryChannel.CpuLoad] >= 20,
            Stay = i => i.UserAway && i[HistoryChannel.CpuLoad] >= 15,
            Value = i => i[HistoryChannel.CpuLoad],
            Advice = L("Ver os programas indicados: costumam ser atualizações, indexação ou software indesejado.")
        },
        new TelemetryRule
        {
            Id = "idle_gpu", Title = L("GPU a trabalhar sem ninguém ao PC"), Area = HistoryArea.Gpu, Severity = RuleSeverity.Attention, Dimension = RuleDimension.Cpu,
            SustainSeconds = 120, Unit = "%",
            Start = i => i.UserAway && i[HistoryChannel.GpuLoad] >= 50,
            Stay = i => i.UserAway && i[HistoryChannel.GpuLoad] >= 40,
            Value = i => i[HistoryChannel.GpuLoad],
            Advice = L("Um jogo aberto em segundo plano ou um launcher é o mais comum. Se nada o justificar, analisar o PC contra mineradores.")
        },
        new TelemetryRule
        {
            Id = "idle_disk", Title = L("Disco a trabalhar sem ninguém ao PC"), Area = HistoryArea.Disk, Severity = RuleSeverity.Attention, Dimension = RuleDimension.Io,
            SustainSeconds = 180, Unit = "%",
            Start = i => i.UserAway && i[HistoryChannel.DiskActivity] >= 80,
            Stay = i => i.UserAway && i[HistoryChannel.DiskActivity] >= 60,
            Value = i => i[HistoryChannel.DiskActivity],
            Advice = L("Costuma ser antivírus, cópias de segurança, atualizações ou sincronização. Só preocupa se for diário e longo.")
        },
        new TelemetryRule
        {
            Id = "memory_pressure", Title = L("Memória quase esgotada"), Area = HistoryArea.Memory, Severity = RuleSeverity.Alert, Dimension = RuleDimension.Memory,
            SustainSeconds = 30, Unit = "%",
            Start = i => i[HistoryChannel.CommitPercent] >= 90,
            Stay = i => i[HistoryChannel.CommitPercent] >= 87,
            Value = i => i[HistoryChannel.CommitPercent],
            Advice = L("Fechar os programas indicados quando não são precisos ou aumentar o ficheiro de paginação do Windows. Se for frequente, mais RAM resolve.")
        },
        new TelemetryRule
        {
            Id = "fan_stopped", Title = L("Ventoinha parada com a CPU quente"), Area = HistoryArea.Fans, Severity = RuleSeverity.Alert, Dimension = RuleDimension.Cpu,
            SustainSeconds = 30, Unit = "°C",
            Start = i => i[HistoryChannel.FanMinRpm] <= 0 && i[HistoryChannel.CpuTemp] >= 70,
            Stay = i => i[HistoryChannel.FanMinRpm] <= 0 && i[HistoryChannel.CpuTemp] >= 65,
            Value = i => i[HistoryChannel.CpuTemp],
            Advice = L("Verificar o cabo e o rolamento da ventoinha e a curva definida na BIOS.")
        }
    };

    public static TelemetryRule Find(string id)
    {
        foreach (TelemetryRule rule in All)
        {
            if (rule.Id == id)
                return rule;
        }

        return null;
    }

    public static string Label(RuleSeverity severity) => severity switch
    {
        RuleSeverity.Alert => L("Alerta"),
        RuleSeverity.Attention => L("Atenção"),
        _ => L("Estável")
    };
}
