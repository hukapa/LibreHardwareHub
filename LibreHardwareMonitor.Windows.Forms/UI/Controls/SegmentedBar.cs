// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;

namespace LibreHardwareMonitor.Windows.Forms.UI.Controls;

/// <summary>Row of mutually exclusive options in one rounded track; click or Left/Right to choose. Sizes itself to its texts.</summary>
public sealed class SegmentedBar : Control, IThemedControl
{
    private string[] _items = Array.Empty<string>();
    private int[] _edges = { 0 };
    private int _selected = -1;
    private int _hover = -1;

    public SegmentedBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.PageTabList;
        Height = LogicalToDeviceUnits(32);
    }

    /// <summary>Raised when the user chooses another option (not when the code does).</summary>
    public event EventHandler SelectionChanged;

    public int SelectedIndex
    {
        get => _selected;
        set
        {
            if (value == _selected)
                return;

            _selected = value;
            Invalidate();
        }
    }

    public void SetItems(string[] items, int selected)
    {
        _items = items;
        _selected = selected;
        _edges = new int[items.Length + 1];
        int pad = LogicalToDeviceUnits(24);
        for (int i = 0; i < items.Length; i++)
            _edges[i + 1] = _edges[i] + TextRenderer.MeasureText(items[i], FluentStyle.UiFontSemibold, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + pad;

        Width = _edges[^1] + (LogicalToDeviceUnits(3) * 2);
        Invalidate();
    }

    public void ApplyTheme(Theme theme) => Invalidate();

    private int HitTest(int x)
    {
        x -= LogicalToDeviceUnits(3);
        for (int i = 0; i < _items.Length; i++)
        {
            if (x >= _edges[i] && x < _edges[i + 1])
                return i;
        }

        return -1;
    }

    private void Choose(int index)
    {
        if (index < 0 || index >= _items.Length || index == _selected)
            return;

        SelectedIndex = index;
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int hover = HitTest(e.X);
        if (hover == _hover)
            return;

        _hover = hover;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = -1;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left)
            return;

        Focus();
        Choose(HitTest(e.X));
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is not (Keys.Left or Keys.Right))
            return;

        Choose(_selected + (e.KeyCode == Keys.Left ? -1 : 1));
        e.Handled = true;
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

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme theme = Theme.Current;
        Graphics g = e.Graphics;
        Color parent = Parent?.BackColor ?? theme.BackgroundColor;
        g.Clear(parent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float radius = LogicalToDeviceUnits(FluentStyle.ControlCornerLogical);
        RectangleF track = new(0.5f, 0.5f, Width - 1f, Height - 1f);
        FluentStyle.FillRounded(g, FluentStyle.Blend(parent, theme.ForegroundColor, 0.05), track, radius);
        FluentStyle.DrawRounded(g, Focused && ShowFocusCues ? theme.AccentColor : theme.SurfaceStrokeColor, track, radius);

        int inset = LogicalToDeviceUnits(3);
        for (int i = 0; i < _items.Length; i++)
        {
            Rectangle item = new(inset + _edges[i], inset, _edges[i + 1] - _edges[i], Height - (inset * 2));
            bool selected = i == _selected;
            if (selected)
                FluentStyle.FillRounded(g, theme.AccentColor, item, radius - 1);
            else if (i == _hover)
                FluentStyle.FillRounded(g, FluentStyle.Blend(parent, theme.ForegroundColor, 0.1), item, radius - 1);

            TextRenderer.DrawText(g, _items[i], selected ? FluentStyle.UiFontSemibold : FluentStyle.UiFont, item, selected ? theme.AccentForegroundColor : theme.ForegroundColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }
    }
}
