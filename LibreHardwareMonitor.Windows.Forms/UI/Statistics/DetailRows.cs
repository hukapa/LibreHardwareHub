// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI.Statistics;

/// <summary>One figure of the detail page: what it is, its value and a short note (when it happened, what was running).</summary>
public sealed class StatTile : Control, IThemedControl, IWrapGridItem
{
    private const TextFormatFlags Flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;

    private string _value = string.Empty;
    private string _note = string.Empty;

    public StatTile(string caption)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        Text = caption;
    }

    public bool FullRow => false;

    public int HeightForWidth(int width) => LogicalToDeviceUnits(92);

    public void SetValue(string value, string note)
    {
        _value = value;
        _note = note ?? string.Empty;
        AccessibleName = $"{Text}: {value}. {_note}";
        Invalidate();
    }

    public void ApplyTheme(Theme theme)
    {
        BackColor = theme.BackgroundColor;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme theme = Theme.Current;
        Graphics g = e.Graphics;
        g.Clear(theme.BackgroundColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        RectangleF bounds = new(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        FluentStyle.FillRounded(g, theme.SurfaceColor, bounds, LogicalToDeviceUnits(theme.CornerRadius + 2));
        FluentStyle.DrawRounded(g, theme.SurfaceStrokeColor, bounds, LogicalToDeviceUnits(theme.CornerRadius + 2));

        int pad = LogicalToDeviceUnits(14);
        int width = Width - (pad * 2);
        int small = FluentStyle.UiFontSmall.Height;
        int big = FluentStyle.DisplayFont.Height;
        int y = (Height - (small * 2) - big) / 2;
        TextRenderer.DrawText(g, Text, FluentStyle.UiFontSmall, new Rectangle(pad, y, width, small), theme.MutedForegroundColor, Flags);
        TextRenderer.DrawText(g, _value, FluentStyle.DisplayFont, new Rectangle(pad, y + small, width, big), theme.ForegroundColor, Flags);
        TextRenderer.DrawText(g, _note, FluentStyle.UiFontSmall, new Rectangle(pad, y + small + big, width, small), theme.MutedForegroundColor, Flags);
    }
}

/// <summary>One occurrence on the detail page: when, how long, how bad, which programs weighed the most and the state of the machine.</summary>
public sealed class IncidentRow : Control, IThemedControl
{
    private const TextFormatFlags Flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-PT");

    private readonly bool _divider;
    private readonly string _when;
    private readonly string _duration;
    private readonly string _peak;
    private readonly string _programs;
    private readonly string _context;

    public IncidentRow(HistoryIncident incident, bool showTitle, bool divider)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        _divider = divider;
        _when = HistoryProblem.FormatWhen(incident.StartUtc);
        _duration = incident.Seconds > 0 ? "durou " + TelemetryRule.FormatDuration(incident.Seconds) : "fim não registado";
        _peak = float.IsNaN(incident.Peak) || incident.Rule is not { } rule ? string.Empty : rule.FormatPeak(incident.Peak);
        _programs = (showTitle ? incident.Title + ". " : string.Empty) + DescribePrograms(incident);
        _context = DescribeContext(incident);
        AccessibleName = $"{_when}, {_duration}, {_peak}. {_programs} {_context}";
        Height = LogicalToDeviceUnits(54);
    }

    public void ApplyTheme(Theme theme)
    {
        BackColor = theme.SurfaceColor;
        Invalidate();
    }

    /// <summary>"RobloxStudioBeta 4,8 GB (3 processos), brave 850 MB".</summary>
    private static string DescribePrograms(HistoryIncident incident)
    {
        if (incident.Processes.Count == 0)
            return incident.Foreground == null ? "Nenhum programa se destacou" : $"Nenhum programa se destacou; {AppUsage.DisplayName(incident.Foreground)} estava à frente";

        List<string> parts = new();
        foreach (IncidentProcess p in incident.Processes)
        {
            string value = p.Unit == "MB" && p.Value >= 1024 ? string.Format(Pt, "{0:F1} GB", p.Value / 1024)
                : p.Unit == "MB" ? string.Format(Pt, "{0:F0} MB", p.Value)
                : p.Unit == "% CPU" ? string.Format(Pt, "{0:0.#} % da CPU", p.Value)
                : string.Format(Pt, "{0:0.0#} {1}", p.Value, p.Unit);
            parts.Add($"{AppUsage.DisplayName(p.Name)} {value}" + (p.Count > 1 ? $" ({p.Count} processos)" : string.Empty));
        }

        return string.Join(", ", parts);
    }

    private static string DescribeContext(HistoryIncident incident)
    {
        List<string> parts = new();
        if (incident.Foreground != null && incident.Processes.Count > 0)
            parts.Add("À frente: " + AppUsage.DisplayName(incident.Foreground));
        foreach ((HistoryChannel channel, float value) in incident.Context)
            parts.Add($"{HistoryChannels.Name(channel)} {ChartData.Format(channel, value)}");

        return string.Join("  ·  ", parts);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme theme = Theme.Current;
        Graphics g = e.Graphics;
        g.Clear(theme.SurfaceColor);
        if (_divider)
        {
            using Pen pen = new(theme.LineColor);
            g.DrawLine(pen, 0, 0, Width, 0);
        }

        int normal = FluentStyle.UiFont.Height;
        int small = FluentStyle.UiFontSmall.Height;
        int gap = LogicalToDeviceUnits(2);
        int y = (Height - normal - small - gap) / 2;
        int y2 = y + normal + gap;
        int first = LogicalToDeviceUnits(118);
        int second = LogicalToDeviceUnits(136);
        int rest = first + second;
        TextRenderer.DrawText(g, _when, FluentStyle.UiFont, new Rectangle(0, y, first - 4, normal), theme.ForegroundColor, Flags);
        TextRenderer.DrawText(g, _duration, FluentStyle.UiFontSmall, new Rectangle(0, y2, first - 4, small), theme.MutedForegroundColor, Flags);
        TextRenderer.DrawText(g, _peak, FluentStyle.UiFontSemibold, new Rectangle(first, y, second - 8, normal), theme.ForegroundColor, Flags);
        TextRenderer.DrawText(g, _programs, FluentStyle.UiFont, new Rectangle(rest, y, Width - rest, normal), theme.ForegroundColor, Flags);
        TextRenderer.DrawText(g, _context, FluentStyle.UiFontSmall, new Rectangle(rest, y2, Width - rest, small), theme.MutedForegroundColor, Flags);
    }
}
