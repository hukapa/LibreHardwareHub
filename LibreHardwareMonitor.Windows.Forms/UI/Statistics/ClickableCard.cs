// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;

namespace LibreHardwareMonitor.Windows.Forms.UI.Statistics;

/// <summary>
/// Rounded surface that behaves like a button: hand cursor, accent outline on hover and focus, click, Enter and Space.
/// Derived cards only draw their content; one that is not <see cref="Clickable" /> is a plain surface.
/// </summary>
public abstract class ClickableCard : Control, IThemedControl
{
    protected const TextFormatFlags TextLeft = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
    protected const TextFormatFlags TextRight = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
    protected const TextFormatFlags TextWrap = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;

    protected ClickableCard()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.PushButton;
    }

    private bool _clickable = true;

    public bool Clickable
    {
        get => _clickable;
        set
        {
            if (_clickable == value)
                return;

            _clickable = TabStop = value;
            Cursor = value ? Cursors.Hand : Cursors.Default;
            Hovered = false;
            Invalidate();
        }
    }

    protected bool Hovered { get; private set; }

    /// <summary>Surface under the content, slightly lifted while the pointer is over it.</summary>
    protected Color Surface => Hovered ? FluentStyle.Blend(Theme.Current.SurfaceColor, Theme.Current.ForegroundColor, 0.025) : Theme.Current.SurfaceColor;

    public virtual void ApplyTheme(Theme theme)
    {
        BackColor = theme.BackgroundColor;
        Invalidate();
    }

    protected abstract void PaintContent(Graphics g, Theme theme);

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 2 || Height <= 2)
            return;

        Theme theme = Theme.Current;
        Graphics g = e.Graphics;
        g.Clear(Parent?.BackColor ?? theme.BackgroundColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        RectangleF bounds = FluentStyle.Outline(Size);
        float radius = LogicalToDeviceUnits(theme.CornerRadius + 2);
        FluentStyle.FillRounded(g, Surface, bounds, radius);
        Color stroke = Focused && ShowFocusCues ? theme.AccentColor : Hovered ? FluentStyle.Blend(theme.SurfaceStrokeColor, theme.AccentColor, 0.6) : theme.SurfaceStrokeColor;
        FluentStyle.DrawRounded(g, stroke, bounds, radius);
        PaintContent(g, theme);
    }

    protected static int Measure(string text, Font font, int width) =>
        string.IsNullOrEmpty(text) ? 0 : TextRenderer.MeasureText(text, font, new Size(Math.Max(1, width), 0), TextWrap).Height;

    protected static int TextWidth(string text, Font font) =>
        TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;

    /// <summary>Line of detail: a hairline, what it is on the left and its value on the right. The value keeps its space; the label gives way.</summary>
    protected void DrawDetail(Graphics g, Theme theme, Rectangle bounds, string label, string value, Color color)
    {
        using (SolidBrush line = new(theme.LineColor))
            g.FillRectangle(line, bounds.X, bounds.Y, bounds.Width, 1);

        int gap = LogicalToDeviceUnits(12);
        int labelWidth = Math.Min(TextWidth(label, FluentStyle.UiFontSmall), bounds.Width / 2);
        TextRenderer.DrawText(g, label, FluentStyle.UiFontSmall, new Rectangle(bounds.X, bounds.Y, labelWidth, bounds.Height), theme.MutedForegroundColor, TextLeft);
        TextRenderer.DrawText(g, value, FluentStyle.UiFontSmallBold, new Rectangle(bounds.X + labelWidth + gap, bounds.Y, bounds.Width - labelWidth - gap, bounds.Height), color, TextRight);
    }

    /// <summary>Right-pointing chevron centred on a point.</summary>
    protected void DrawChevron(Graphics g, Pen pen, float x, float y)
    {
        float size = LogicalToDeviceUnits(4);
        g.DrawLine(pen, x - (size / 2), y - size, x + (size / 2), y);
        g.DrawLine(pen, x + (size / 2), y, x - (size / 2), y + size);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        Hovered = _clickable;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        Hovered = false;
        Invalidate();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        Hovered = false;
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnClick(EventArgs e)
    {
        if (_clickable)
            base.OnClick(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Enter or Keys.Space)
        {
            e.Handled = true;
            OnClick(EventArgs.Empty);
        }
    }
}
