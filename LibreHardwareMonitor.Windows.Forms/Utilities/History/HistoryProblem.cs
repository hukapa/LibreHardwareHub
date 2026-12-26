// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;

namespace LibreHardwareMonitor.Windows.Forms.Utilities.History;

/// <summary>
/// Everything one rule found over a period, as a single thing to act on: the same alert 28 times is one problem, not 28
/// rows. Uses the incidents detected live (they know the programs) and falls back to the recorded minutes for rules
/// that only matched there.
/// </summary>
public sealed class HistoryProblem
{
    public TelemetryRule Rule { get; private init; }
    public int Episodes { get; private set; }
    public int Days { get; private set; }
    public double Seconds { get; private set; }
    public float Peak { get; private set; } = float.NaN;
    public DateTime PeakUtc { get; private set; }
    public DateTime LastUtc { get; private set; }

    /// <summary>The last occurrence already ended (an incident without an end is still going on).</summary>
    public bool IsOver => Incidents.Count > 0 ? Incidents[^1].EndUtc.HasValue : DateTime.UtcNow - LastUtc > TimeSpan.FromMinutes(10);

    /// <summary>Oldest first; empty when the rule only matched over the recorded minutes.</summary>
    public List<HistoryIncident> Incidents { get; } = new();

    /// <summary>Program that shows up as the busiest most often, and in how many of the incidents; null when unknown.</summary>
    public string Culprit { get; private set; }
    public int CulpritCount { get; private set; }

    /// <summary>One problem per rule, worst first.</summary>
    public static List<HistoryProblem> Group(List<HistoryIncident> incidents, List<HistoryFinding> findings)
    {
        Dictionary<string, HistoryProblem> byRule = new();
        foreach (HistoryIncident incident in incidents)
        {
            if (incident.Rule is not { } rule)
                continue;

            if (!byRule.TryGetValue(rule.Id, out HistoryProblem problem))
                byRule[rule.Id] = problem = new HistoryProblem { Rule = rule };
            problem.Add(incident);
        }

        foreach (HistoryFinding f in findings)
        {
            if (!byRule.ContainsKey(f.Rule.Id))
                byRule[f.Rule.Id] = new HistoryProblem { Rule = f.Rule, Episodes = f.Episodes, Days = f.Days.Count, Seconds = f.Seconds, Peak = f.Peak, PeakUtc = f.PeakUtc, LastUtc = f.LastUtc };
        }

        List<HistoryProblem> problems = new(byRule.Values);
        foreach (HistoryProblem p in problems)
            p.Finish();

        problems.Sort((a, b) => a.Rule.Severity != b.Rule.Severity ? b.Rule.Severity.CompareTo(a.Rule.Severity) : b.Seconds.CompareTo(a.Seconds));
        return problems;
    }

    /// <summary>"28 vezes em 5 dias, 2 h 10 min no total. O pior chegou a 100 % em 13/12 às 14:20."</summary>
    public string Describe()
    {
        string text = Episodes == 1 ? L("Aconteceu 1 vez") : L($"Aconteceu {Episodes} vezes{(Days > 1 ? L($" em {Days} dias") : string.Empty)}");
        if (Seconds > 0)
            text += $", {TelemetryRule.FormatDuration(Seconds)}" + (Episodes == 1 ? string.Empty : L(" no total"));

        if (!float.IsNaN(Peak))
            text += L($". {(Episodes == 1 ? L("Valor extremo") : L("No pior caso"))}: {Rule.FormatPeak(Peak)} em {FormatWhen(PeakUtc)}");

        return text + ".";
    }

    /// <summary>"Programa mais presente: RobloxStudioBeta (22 de 28 vezes)."; null when no program is known.</summary>
    public string DescribeCulprit()
    {
        if (Culprit == null)
            return null;

        string name = AppUsage.DisplayName(Culprit);
        return Episodes == 1 ? L($"Programa que mais pesava: {name}.") : L($"Programa que mais pesava: {name}, em {CulpritCount} de {Episodes} vezes.");
    }

    public static string FormatWhen(DateTime utc) => utc.ToLocalTime().ToString(L("dd/MM 'às' HH:mm"), Loc.Culture);

    private void Add(HistoryIncident incident)
    {
        Incidents.Add(incident);
        Episodes++;
        Seconds += incident.Seconds;
        if (incident.StartUtc > LastUtc)
            LastUtc = incident.StartUtc;

        if (!float.IsNaN(incident.Peak) && (float.IsNaN(Peak) || (Rule.LowerIsWorse ? incident.Peak < Peak : incident.Peak > Peak)))
        {
            Peak = incident.Peak;
            PeakUtc = incident.StartUtc;
        }
    }

    private void Finish()
    {
        if (Incidents.Count == 0)
            return;

        HashSet<DateTime> days = new();
        Dictionary<string, int> first = new(StringComparer.OrdinalIgnoreCase);
        foreach (HistoryIncident incident in Incidents)
        {
            days.Add(incident.StartUtc.ToLocalTime().Date);
            IncidentProcess top = default;
            foreach (IncidentProcess p in incident.Processes)
            {
                if (top.Name == null || p.Value > top.Value)
                    top = p;
            }

            if (top.Name == null)
                continue;

            int count = first[top.Name] = first.GetValueOrDefault(top.Name) + 1;
            if (count > CulpritCount)
            {
                Culprit = top.Name;
                CulpritCount = count;
            }
        }

        Days = days.Count;
    }
}
