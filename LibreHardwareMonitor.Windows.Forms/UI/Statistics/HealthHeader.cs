// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware.Gpu;
using LibreHardwareMonitor.Windows.Forms.UI.DiskHealth;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI.Statistics;

/// <summary>The verdict of a period in one sentence and three figures that give it context (statistics page and overview).</summary>
public sealed class HealthHeader : Control, IThemedControl
{
    private const int LogicalHeight = 92;
    private const int FigureLogicalWidth = 118;
    private const TextFormatFlags Flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;

    private readonly (string Value, string Caption)[] _figures = new (string, string)[3];
    private string _title = string.Empty;
    private string _subtitle = string.Empty;
    private int _figureCount;
    private RuleSeverity _severity;
    private Pen _glyphPen;

    public HealthHeader()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        Height = LogicalToDeviceUnits(LogicalHeight);
        ApplyTheme(Theme.Current);
    }

    /// <summary>True when the sentence is about a drive, not about the day.</summary>
    public bool ShowsDrive { get; private set; }

    /// <summary>True when the sentence is about the link of the graphics card.</summary>
    public bool ShowsLink { get; private set; }

    public void SetData(HistoryAnalysis a)
    {
        HashSet<DateTime> days = new();
        foreach (HistoryBucket b in a.Buckets)
            days.Add(b.Utc.ToLocalTime().Date);

        _figures[0] = (ChartData.FormatMinutes(a.RecordedMinutes), L("registadas"));
        _figures[1] = a.IsDaily ? (L($"{days.Count} de {a.Range.DayCount}"), L("dias com dados")) : ($"{a.Coverage * 100:F0} %", L("do período coberto"));
        int episodes = 0;
        foreach (HistoryProblem p in a.Problems)
            episodes += p.Episodes;
        _figures[2] = (episodes.ToString(), episodes == 1 ? L("ocorrência") : L("ocorrências"));
        _figureCount = 3;
        SetVerdict(a, L("Veja o que fazer mais abaixo."));
    }

    /// <summary>
    /// The day so far, for the overview. A problem that is already over is told as such, in the past: next to cards that show
    /// everything normal, a red "there is a problem" would be a contradiction.
    /// </summary>
    /// <param name="a">The history of the day; null when there is none.</param>
    /// <param name="drive">The drive in the worst condition; null when all of them are well.</param>
    /// <param name="drives">How many drives need attention.</param>
    /// <param name="link">The link of the graphics card when it has fewer lanes than it should.</param>
    public void SetToday(HistoryAnalysis a, DiskHealthReport drive, int drives, PcieLink? link)
    {
        _figureCount = 0;
        if (a?.Apps.Count > 0)
            _figures[_figureCount++] = (a.Apps[0].Name, L("mais usado hoje"));
        if (a != null)
            _figures[_figureCount++] = (ChartData.FormatMinutes(a.RecordedMinutes), L("registadas hoje"));

        List<HistoryProblem> alerts = a?.Problems.FindAll(p => p.Rule.Severity == RuleSeverity.Alert);
        bool alertNow = alerts?.Exists(p => !p.IsOver) == true;

        // Losing data is worse than anything the day can bring; a drive that is only worth watching waits for its turn.
        ShowsDrive = drive != null && (drive.Level == DiskHealthLevel.Bad || !alertNow);
        ShowsLink = link != null && !ShowsDrive && !alertNow;
        if (ShowsDrive)
        {
            SetDrive(drive, drives);
            return;
        }

        if (ShowsLink)
        {
            _severity = RuleSeverity.Attention;
            _title = L("A placa gráfica não está a usar a ligação toda");
            _subtitle = L($"Usa {link.Value.Width} das {link.Value.MaxWidth} vias PCIe que suporta.") + " " + L("Clique para ver o que fazer.");
            ShowVerdict();
            return;
        }

        if (alerts.Count == 0 || alertNow)
        {
            SetVerdict(a, L("Clique para ver o que fazer."));
            return;
        }

        HistoryProblem main = alerts[0];
        string what = L($"{main.Rule.Title.ToLowerFirst()}, às {main.LastUtc.ToLocalTime():HH:mm}");
        _severity = RuleSeverity.Stable;
        _title = L("Agora está tudo bem");
        _subtitle = (alerts.Count == 1 ? L($"Hoje houve um problema, que já passou: {what}.") : L($"Hoje houve {alerts.Count} problemas, que já passaram. O principal: {what}."))
                    + " " + (main.DescribeCulprit() ?? L("Clique para ver o que fazer."));
        ShowVerdict();
    }

    private void SetDrive(DiskHealthReport drive, int drives)
    {
        bool bad = drive.Level == DiskHealthLevel.Bad;
        _severity = bad ? RuleSeverity.Alert : RuleSeverity.Attention;
        _title = drives > 1 ? L($"Há {drives} discos a precisar de atenção") : bad ? L("Há um disco em mau estado") : L("Há um disco a precisar de atenção");
        string name = drive.Volumes.Length > 0 ? $"{drive.Name} ({drive.Volumes})" : drive.Name;
        _subtitle = $"{name}: {drive.MainFinding?.Text} " + (bad ? L("Faça já uma cópia dos seus dados.") : L("Clique para ver o que fazer."));
        ShowVerdict();
    }

    private void SetVerdict(HistoryAnalysis a, string hint)
    {
        _severity = a.Problems.Count > 0 ? a.Problems[0].Rule.Severity : RuleSeverity.Stable;
        int alerts = a.Problems.FindAll(p => p.Rule.Severity == RuleSeverity.Alert).Count;
        _title = alerts > 0 ? alerts == 1 ? L("Há um problema a resolver") : L($"Há {alerts} problemas a resolver")
            : a.Problems.Count > 0 ? a.Problems.Count == 1 ? L("Tudo estável, com um ponto a rever") : L($"Tudo estável, com {a.Problems.Count} pontos a rever")
            : L("Está tudo bem com o PC");
        _subtitle = a.Problems.Count > 0 ? L($"O principal: {a.Problems[0].Rule.Title.ToLowerFirst()}. {hint}")
            : L("Temperaturas, memória e consumo em segundo plano dentro do normal.");
        ShowVerdict();
    }

    private void ShowVerdict()
    {
        AccessibleName = _title + ". " + _subtitle;
        Invalidate();
    }

    public void ApplyTheme(Theme theme)
    {
        BackColor = theme.BackgroundColor;
        _glyphPen?.Dispose();
        _glyphPen = new Pen(theme.SurfaceColor, LogicalToDeviceUnits(1) * 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme theme = Theme.Current;
        Graphics g = e.Graphics;
        g.Clear(theme.BackgroundColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color state = AreaSummary.ColorOf(theme, _severity);
        RectangleF bounds = FluentStyle.Outline(Size);
        float radius = LogicalToDeviceUnits(theme.CornerRadius + 2);
        FluentStyle.FillRounded(g, FluentStyle.Blend(theme.SurfaceColor, state, 0.06), bounds, radius);
        FluentStyle.DrawRounded(g, FluentStyle.Blend(theme.SurfaceStrokeColor, state, 0.25), bounds, radius);

        int pad = LogicalToDeviceUnits(20);
        int badge = LogicalToDeviceUnits(40);
        RectangleF circle = new(pad, (Height - badge) / 2f, badge, badge);
        FluentStyle.FillRounded(g, state, circle, badge / 2f);
        DrawGlyph(g, circle.X + (badge / 2f), circle.Y + (badge / 2f), LogicalToDeviceUnits(8));

        // The figures give way before the sentence does.
        int figure = LogicalToDeviceUnits(FigureLogicalWidth);
        int left = pad + badge + LogicalToDeviceUnits(16);
        int shown = Math.Clamp((Width - left - LogicalToDeviceUnits(300)) / figure, 0, _figureCount);
        int textWidth = Width - left - (shown * figure) - pad;
        int titleHeight = FluentStyle.DisplayFont.Height;
        int subHeight = FluentStyle.UiFont.Height + 2;
        int y = (Height - titleHeight - subHeight) / 2;
        TextRenderer.DrawText(g, _title, FluentStyle.DisplayFont, new Rectangle(left, y, textWidth, titleHeight), theme.ForegroundColor, Flags);
        TextRenderer.DrawText(g, _subtitle, FluentStyle.UiFont, new Rectangle(left, y + titleHeight, textWidth, subHeight), theme.MutedForegroundColor, Flags);

        for (int i = 0; i < shown; i++)
        {
            int x = Width - ((shown - i) * figure);
            TextRenderer.DrawText(g, _figures[i].Value, FluentStyle.UiFontSemibold, new Rectangle(x, y + titleHeight - FluentStyle.UiFontSemibold.Height, figure, FluentStyle.UiFontSemibold.Height), theme.ForegroundColor, Flags);
            TextRenderer.DrawText(g, _figures[i].Caption, FluentStyle.UiFontSmall, new Rectangle(x, y + titleHeight, figure, subHeight), theme.MutedForegroundColor, Flags);
        }
    }

    // A tick when all is well, an exclamation mark otherwise.
    private void DrawGlyph(Graphics g, float x, float y, float size)
    {
        if (_severity == RuleSeverity.Stable)
        {
            g.DrawLine(_glyphPen, x - size, y, x - (size * 0.2f), y + (size * 0.75f));
            g.DrawLine(_glyphPen, x - (size * 0.2f), y + (size * 0.75f), x + size, y - (size * 0.7f));
            return;
        }

        g.DrawLine(_glyphPen, x, y - size, x, y + (size * 0.25f));
        g.DrawLine(_glyphPen, x, y + size, x, y + size + 0.1f);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _glyphPen?.Dispose();

        base.Dispose(disposing);
    }
}

internal static class SentenceText
{
    /// <summary>Lower-cases the first letter to continue a sentence, except in acronyms ("CPU demasiado quente").</summary>
    public static string ToLowerFirst(this string text) =>
        text.Length < 2 || char.IsUpper(text[1]) ? text : char.ToLowerInvariant(text[0]) + text[1..];
}
