// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI.Statistics;

/// <summary>"Analise Automatica" (what the rule catalog found) and "Incidentes e Picos do Periodo" (newest first).</summary>
public sealed partial class StatisticsPanel
{
    private const int MaxIncidentRows = 40;
    private const int MaxPeakRows = 14;

    private FluentSectionCard _analysisCard;
    private FluentBadge _analysisBadge;
    private Label _analysisSummary;
    private StackPanel _findings;
    private FluentSectionCard _incidentsCard;
    private StackPanel _incidentRows;

    private void BuildLists()
    {
        _analysisBadge = new FluentBadge { Height = LogicalToDeviceUnits(24) };
        _analysisSummary = new Label { AutoSize = false, Height = FluentStyle.UiFont.Height + 4, Font = FluentStyle.UiFont, AutoEllipsis = true, Tag = PageMetrics.Fill };
        ToolbarRow header = new() { OnSurface = true, Dock = DockStyle.Top };
        header.Controls.Add(_analysisBadge);
        header.Controls.Add(_analysisSummary);
        _findings = new StackPanel { OnSurface = true, Dock = DockStyle.Top, Gap = 0 };
        _analysisCard = new FluentSectionCard { Title = "Análise automática", Subtitle = "As mesmas regras que vigiam o PC em tempo real, aplicadas aos minutos registados", AutoHeight = true };
        _analysisCard.Controls.Add(_findings);
        _analysisCard.Controls.Add(header);

        _incidentRows = new StackPanel { OnSurface = true, Dock = DockStyle.Top, Gap = 0 };
        _incidentsCard = new FluentSectionCard { Title = "Incidentes e picos do período", Subtitle = "Mais recentes primeiro, em hora local", AutoHeight = true };
        _incidentsCard.Controls.Add(_incidentRows);

        _page.Controls.Add(_analysisCard);
        _page.Controls.Add(_incidentsCard);
    }

    private void RelayoutLists()
    {
        _findings.PerformLayout();
        _incidentRows.PerformLayout();
        _analysisCard.PerformLayout();
        _incidentsCard.PerformLayout();
    }

    private void SetListsVisible(bool visible)
    {
        _analysisCard.Visible = visible;
        _incidentsCard.Visible = visible;
    }

    private void ApplyLists(HistoryAnalysis a)
    {
        SetListsVisible(true);
        (string label, BadgeStyle style) = a.Overall switch
        {
            RuleSeverity.Alert => ("Alerta", BadgeStyle.Danger),
            RuleSeverity.Attention => ("Atenção", BadgeStyle.Warning),
            _ => ("Estável", BadgeStyle.Success)
        };
        _analysisBadge.SetBadge(label, style);
        _analysisSummary.Text = a.Findings.Count == 0 && a.Incidents.Count == 0
            ? "Nenhuma regra disparou: temperaturas, memória e consumo em segundo plano dentro do normal."
            : $"{a.Findings.Count} {(a.Findings.Count == 1 ? "achado" : "achados")} nos minutos registados, {a.Incidents.Count} {(a.Incidents.Count == 1 ? "incidente" : "incidentes")} detetados em tempo real.";

        List<Control> findings = new();
        foreach (HistoryFinding f in a.Findings)
            findings.Add(new NoteLabel($"[{TelemetryRuleCatalog.Label(f.Rule.Severity)}] {f.Describe()}. {f.Rule.Advice}"));
        Replace(_findings, findings);

        List<Control> rows = new();
        for (int i = a.Incidents.Count - 1; i >= 0 && rows.Count < MaxIncidentRows; i--)
            rows.Add(IncidentRow(a.Incidents[i]));

        int peaks = 0;
        foreach (DailyPeak p in a.Peaks)
        {
            if (peaks++ >= MaxPeakRows)
                break;

            string fg = p.Foreground != null ? $" · em primeiro plano: {p.Foreground}" : string.Empty;
            SettingRow row = new($"Pico diário · {HistoryChannels.Name(p.Channel)}", $"{Local(p.Utc)}{fg}", null) { ShowDivider = rows.Count > 0 };
            row.SetValue($"{p.Value:F0} °C", "máximo do dia");
            rows.Add(row);
        }

        if (rows.Count == 0)
            rows.Add(new NoteLabel("Sem incidentes nem picos registados neste período."));
        Replace(_incidentRows, rows);

        _analysisCard.PerformLayout();
        _incidentsCard.PerformLayout();
    }

    private static SettingRow IncidentRow(HistoryIncident incident)
    {
        string duration = incident.EndUtc is DateTime end ? TelemetryRule.FormatDuration((end - incident.StartUtc).TotalSeconds) : "em curso ou sem fim registado";
        string detail = Local(incident.StartUtc) + " · " + duration;
        if (incident.Processes.Count > 0)
        {
            detail += " · ";
            for (int i = 0; i < incident.Processes.Count; i++)
            {
                IncidentProcess p = incident.Processes[i];
                detail += (i > 0 ? ", " : string.Empty) + $"{p.Name} {p.Value:F1} {p.Unit}";
            }
        }

        SettingRow row = new(incident.Title, detail, null);
        row.SetValue(float.IsNaN(incident.Peak) ? "-" : $"{incident.Peak:F0} {incident.Unit}", TelemetryRuleCatalog.Label(incident.Severity));
        return row;
    }

    // Swaps the rows of a list, disposing the old ones (their fonts and handles go with them).
    private static void Replace(StackPanel list, List<Control> rows)
    {
        list.SuspendLayout();
        while (list.Controls.Count > 0)
        {
            Control old = list.Controls[0];
            list.Controls.RemoveAt(0);
            old.Dispose();
        }

        if (rows.Count > 0 && rows[0] is SettingRow first)
            first.ShowDivider = false;

        foreach (Control row in rows)
            Theme.Current.Apply(row);

        list.Controls.AddRange(rows.ToArray());
        list.ResumeLayout(true);
    }

    private static string Local(DateTime utc) => utc.ToLocalTime().ToString("dd/MM HH:mm", Pt);
}
