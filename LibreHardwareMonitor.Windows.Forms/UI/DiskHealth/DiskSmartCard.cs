// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Statistics;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;

namespace LibreHardwareMonitor.Windows.Forms.UI.DiskHealth;

/// <summary>
/// The S.M.A.R.T. values of one group, by their plain names. A click on a value (or Enter) opens under it what it means and
/// how this drive is doing; one is open at a time.
/// </summary>
public sealed class DiskSmartCard : ClickableCard, IWrapGridItem
{
    private const int PadLogical = 18;
    private const int TitleLogical = 48;
    private const int RowLogical = 32;
    private const int StateLogical = 64;
    private const int ChevronLogical = 20;

    private readonly bool _judged;
    private List<DiskSmartRow> _rows = new();
    private int _open = -1;
    private int _current = -1;
    private int _hover = -1;

    /// <param name="title">What the group is.</param>
    /// <param name="judged">True when the values tell if the drive is well, so each one has a state.</param>
    public DiskSmartCard(string title, bool judged)
    {
        Text = AccessibleName = title;
        AccessibleRole = AccessibleRole.List;
        _judged = judged;
        Clickable = false; // The rows are, not the card.
        TabStop = true;
    }

    public bool FullRow => false;

    public int HeightForWidth(int width) =>
        LogicalToDeviceUnits(TitleLogical + (_rows.Count * RowLogical) + PadLogical) + (_open >= 0 ? DetailHeight(_rows[_open], width - (2 * LogicalToDeviceUnits(PadLogical))) : 0);

    public void SetRows(List<DiskSmartRow> rows)
    {
        // The same drive always has the same values; a different list is another drive.
        if (rows.Count != _rows.Count)
            _open = _current = _hover = -1;

        _rows = rows;
        Invalidate();
    }

    public void CloseDetail()
    {
        _open = _current = -1;
    }

    // ---- Drawing ----

    protected override void PaintContent(Graphics g, Theme theme)
    {
        int pad = LogicalToDeviceUnits(PadLogical);
        int width = Width - (pad * 2);
        int row = LogicalToDeviceUnits(RowLogical);
        int y = LogicalToDeviceUnits(TitleLogical);
        TextRenderer.DrawText(g, Text, FluentStyle.UiFontSemibold, new Rectangle(pad, 0, width, y), theme.ForegroundColor, TextLeft);

        using SolidBrush line = new(theme.LineColor);
        using SolidBrush lit = new(theme.HoverBackgroundColor);
        using Pen chevron = new(theme.MutedForegroundColor, 1.25f);
        for (int i = 0; i < _rows.Count; i++)
        {
            Rectangle bounds = new(pad, y, width, row);
            int detail = i == _open ? DetailHeight(_rows[i], width) : 0;
            int bleed = LogicalToDeviceUnits(8);
            if (i == _open || i == _hover || (i == _current && Focused && ShowFocusCues))
                g.FillRectangle(lit, pad - bleed, y, width + (bleed * 2), row + detail);

            g.FillRectangle(line, pad, y, width, 1);
            DrawRow(g, theme, chevron, bounds, _rows[i], i == _open);
            y += row;
            if (detail == 0)
                continue;

            DrawDetail(g, theme, _rows[i], new Rectangle(pad, y, width, detail));
            y += detail;
        }
    }

    private void DrawRow(Graphics g, Theme theme, Pen chevron, Rectangle bounds, DiskSmartRow row, bool open)
    {
        float x = bounds.Right - LogicalToDeviceUnits(5), y = bounds.Y + (bounds.Height / 2f), size = LogicalToDeviceUnits(4), tip = open ? -size / 2 : size / 2;
        g.DrawLine(chevron, x - size, y - tip, x, y + tip);
        g.DrawLine(chevron, x, y + tip, x + size, y - tip);

        int right = bounds.Right - LogicalToDeviceUnits(ChevronLogical);
        if (_judged)
        {
            int state = LogicalToDeviceUnits(StateLogical);
            if (StateOf(theme, row) is { } s)
                TextRenderer.DrawText(g, s.Text, FluentStyle.UiFontSmallBold, new Rectangle(right - state, bounds.Y, state, bounds.Height), s.Color, TextRight);
            right -= state;
        }

        // The value keeps its space; the name gives way.
        int gap = LogicalToDeviceUnits(12);
        int value = Math.Min(TextWidth(row.Value, FluentStyle.UiFontSemibold), (right - bounds.X) * 2 / 3);
        TextRenderer.DrawText(g, row.Value, FluentStyle.UiFontSemibold, new Rectangle(right - value, bounds.Y, value, bounds.Height), theme.ForegroundColor, TextRight);
        TextRenderer.DrawText(g, row.Topic.Name, FluentStyle.UiFont, new Rectangle(bounds.X, bounds.Y, right - value - gap - bounds.X, bounds.Height), theme.ForegroundColor, TextLeft);
    }

    private static (string Text, Color Color)? StateOf(Theme theme, DiskSmartRow row) => row.Flag switch
    {
        DiskFindingSeverity.Bad => (L("Mau"), theme.StateHotColor),
        DiskFindingSeverity.Caution => (L("Atenção"), theme.StateWarmColor),
        DiskFindingSeverity.Info => (L("Nota"), theme.MutedForegroundColor),
        _ => row.Good ? (L("Bom"), theme.StateCoolColor) : null
    };

    // What it means, how this drive is doing and, for whoever knows them, the original numbers.
    private static string Verdict(DiskSmartRow row) => row.Flag switch
    {
        DiskFindingSeverity.Bad => L("Neste disco: passou o limite do fabricante. Faça já uma cópia dos seus dados."),
        DiskFindingSeverity.Caution => L("Neste disco: é para vigiar. Faça uma cópia dos dados e veja se o valor muda."),
        DiskFindingSeverity.Info => L("Neste disco: já aconteceu, mas não é sinal de avaria. Veja só se continua a subir."),
        _ => row.Good ? L("Neste disco: está bem.") : null
    };

    private int DetailHeight(DiskSmartRow row, int width)
    {
        int gap = LogicalToDeviceUnits(6);
        int height = Measure(row.Topic.Meaning, FluentStyle.UiFont, width) + (gap * 2);
        if (Verdict(row) is { } verdict)
            height += Measure(verdict, FluentStyle.UiFontSemibold, width) + gap;
        if (row.Technical != null)
            height += Measure(row.Technical, FluentStyle.UiFontSmall, width) + gap;
        return height;
    }

    private void DrawDetail(Graphics g, Theme theme, DiskSmartRow row, Rectangle bounds)
    {
        int gap = LogicalToDeviceUnits(6);
        int y = bounds.Y;
        Line(row.Topic.Meaning, FluentStyle.UiFont, theme.ForegroundColor);
        if (Verdict(row) is { } verdict)
            Line(verdict, FluentStyle.UiFontSemibold, StateOf(theme, row)?.Color ?? theme.ForegroundColor);
        if (row.Technical != null)
            Line(row.Technical, FluentStyle.UiFontSmall, theme.MutedForegroundColor);

        void Line(string text, Font font, Color color)
        {
            int height = Measure(text, font, bounds.Width);
            TextRenderer.DrawText(g, text, font, new Rectangle(bounds.X, y, bounds.Width, height), color, TextWrap);
            y += height + gap;
        }
    }

    // ---- Mouse and keyboard ----

    private int RowAt(int y)
    {
        int row = LogicalToDeviceUnits(RowLogical);
        int top = LogicalToDeviceUnits(TitleLogical);
        for (int i = 0; i < _rows.Count; i++)
        {
            int height = row + (i == _open ? DetailHeight(_rows[i], Width - (2 * LogicalToDeviceUnits(PadLogical))) : 0);
            if (y >= top && y < top + height)
                return i;

            top += height;
        }

        return -1;
    }

    private void Toggle(int index)
    {
        _open = _open == index ? -1 : index;
        _current = index;
        PageMetrics.RelayoutPage(this);
        Invalidate();
    }

    private void SetHover(int index)
    {
        if (_hover == index)
            return;

        _hover = index;
        Cursor = index >= 0 ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        SetHover(RowAt(e.Y));
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        SetHover(-1);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || RowAt(e.Y) is not (>= 0 and int index))
            return;

        Focus();
        Toggle(index);
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_rows.Count == 0)
            return;

        switch (e.KeyCode)
        {
            case Keys.Up or Keys.Down:
                _current = Math.Clamp(_current + (e.KeyCode == Keys.Down ? 1 : -1), 0, _rows.Count - 1);
                Invalidate();
                break;
            case Keys.Enter or Keys.Space when _current >= 0:
                Toggle(_current);
                break;
            default:
                return;
        }

        e.Handled = true;
    }
}
