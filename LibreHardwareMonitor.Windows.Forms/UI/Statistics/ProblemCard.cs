// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI.Statistics;

/// <summary>One problem of the period: what happened, how often, who was behind it and what to do. Opens its area.</summary>
public sealed class ProblemCard : ClickableCard
{
    private const int PadLogical = 16;

    private readonly string _what;
    private readonly string _advice;
    private readonly RuleSeverity _severity;
    private readonly bool _opens;
    private Pen _chevronPen;

    /// <param name="opens">False on the detail page itself, where the card is only information.</param>
    public ProblemCard(HistoryProblem problem, bool opens)
    {
        _severity = problem.Rule.Severity;
        _opens = opens;
        Area = problem.Rule.Area;
        Text = problem.Rule.Title;
        _what = problem.Describe() + (problem.DescribeCulprit() is { } culprit ? " " + culprit : string.Empty);
        _advice = L($"O que fazer: {problem.Rule.Advice}");
        AccessibleName = Text + ". " + _what + " " + _advice;
        if (!opens)
        {
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            Cursor = Cursors.Default;
            AccessibleRole = AccessibleRole.StaticText;
        }

        ApplyTheme(Theme.Current);
    }

    public HistoryArea Area { get; }

    private int TextLeftEdge => LogicalToDeviceUnits(PadLogical + 14);

    private int TextAreaWidth => Math.Max(1, Width - TextLeftEdge - LogicalToDeviceUnits(_opens ? 48 : PadLogical));

    public override void ApplyTheme(Theme theme)
    {
        base.ApplyTheme(theme);
        _chevronPen?.Dispose();
        _chevronPen = new Pen(theme.MutedForegroundColor, LogicalToDeviceUnits(1) * 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        int height = (LogicalToDeviceUnits(14) * 2) + FluentStyle.UiFontSemibold.Height + LogicalToDeviceUnits(8) +
                     Measure(_what, FluentStyle.UiFont, TextAreaWidth) + Measure(_advice, FluentStyle.UiFont, TextAreaWidth);
        if (Height != height)
            Height = height;
    }

    protected override void PaintContent(Graphics g, Theme theme)
    {
        int pad = LogicalToDeviceUnits(14);
        Color state = AreaSummary.ColorOf(theme, _severity);
        FluentStyle.FillRounded(g, state, new RectangleF(LogicalToDeviceUnits(PadLogical), pad, LogicalToDeviceUnits(4), Height - (pad * 2)), LogicalToDeviceUnits(2));

        int x = TextLeftEdge;
        int width = TextAreaWidth;
        int y = pad;
        int titleHeight = FluentStyle.UiFontSemibold.Height;
        int titleWidth = Math.Min(TextWidth(Text, FluentStyle.UiFontSemibold), width);
        TextRenderer.DrawText(g, Text, FluentStyle.UiFontSemibold, new Rectangle(x, y, titleWidth + 2, titleHeight), theme.ForegroundColor, TextLeft);
        TextRenderer.DrawText(g, TelemetryRuleCatalog.Label(_severity), FluentStyle.UiFontSmallBold,
            new Rectangle(x + titleWidth + LogicalToDeviceUnits(10), y, Math.Max(0, width - titleWidth - LogicalToDeviceUnits(10)), titleHeight), state, TextLeft);
        y += titleHeight + LogicalToDeviceUnits(4);

        int height = Measure(_what, FluentStyle.UiFont, width);
        TextRenderer.DrawText(g, _what, FluentStyle.UiFont, new Rectangle(x, y, width, height), theme.ForegroundColor, TextWrap);
        y += height + LogicalToDeviceUnits(4);
        TextRenderer.DrawText(g, _advice, FluentStyle.UiFont, new Rectangle(x, y, width, Height - y), theme.MutedForegroundColor, TextWrap);
        if (_opens)
            DrawChevron(g, _chevronPen, Width - LogicalToDeviceUnits(24), Height / 2f);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _chevronPen?.Dispose();

        base.Dispose(disposing);
    }
}
