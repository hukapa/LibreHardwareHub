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
public class SegmentedBar : Control, IThemedControl
{
    protected const TextFormatFlags Centered = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

    private string[] _items = Array.Empty<string>();
    private int[] _widths = Array.Empty<int>();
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

    /// <summary>Room between the border and the options.</summary>
    protected virtual int Inset => LogicalToDeviceUnits(3);

    /// <summary>Width of an option besides its text, given the width of all the texts.</summary>
    protected virtual int ItemPadding(int texts) => LogicalToDeviceUnits(24);

    protected virtual void FitWidth(int width) => Width = width;

    public void SetItems(string[] items, int selected)
    {
        _items = items;
        _selected = selected;
        _widths = Array.ConvertAll(items, i => TextRenderer.MeasureText(i, FluentStyle.UiFontSemibold, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width);
        _edges = new int[items.Length + 1];
        Arrange();
        FitWidth(_edges[^1] + (Inset * 2));
        Invalidate();
    }

    /// <summary>Places the options again.</summary>
    protected void Arrange()
    {
        int texts = 0;
        foreach (int width in _widths)
            texts += width;

        int padding = ItemPadding(texts);
        for (int i = 0; i < _widths.Length; i++)
            _edges[i + 1] = _edges[i] + _widths[i] + padding;
    }

    protected int TextWidthOf(int index) => _widths[index];

    protected string TextOf(int index) => _items[index];

    public void ApplyTheme(Theme theme) => Invalidate();

    private int HitTest(int x)
    {
        x -= Inset;
        for (int i = 0; i < _items.Length; i++)
        {
            if (x >= _edges[i] && x < _edges[i + 1])
                return i;
        }

        return -1;
    }

    /// <summary>Chooses an option as if the user had clicked it.</summary>
    public void Choose(int index)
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
        PaintTrack(g, theme, parent);
        for (int i = 0; i < _items.Length; i++)
            PaintItem(g, theme, parent, new Rectangle(Inset + _edges[i], Inset, _edges[i + 1] - _edges[i], Height - (Inset * 2)), i, i == _selected, i == _hover);
    }

    protected virtual void PaintTrack(Graphics g, Theme theme, Color parent)
    {
        float radius = LogicalToDeviceUnits(FluentStyle.ControlCornerLogical);
        RectangleF track = FluentStyle.Outline(Size);
        FluentStyle.FillRounded(g, FluentStyle.Blend(parent, theme.ForegroundColor, 0.05), track, radius);
        FluentStyle.DrawRounded(g, Focused && ShowFocusCues ? theme.AccentColor : theme.SurfaceStrokeColor, track, radius);
    }

    protected virtual void PaintItem(Graphics g, Theme theme, Color parent, Rectangle item, int index, bool selected, bool hover)
    {
        float radius = LogicalToDeviceUnits(FluentStyle.ControlCornerLogical) - 1;
        if (selected)
            FluentStyle.FillRounded(g, theme.AccentColor, item, radius);
        else if (hover)
            FluentStyle.FillRounded(g, FluentStyle.Blend(parent, theme.ForegroundColor, 0.1), item, radius);

        TextRenderer.DrawText(g, _items[index], selected ? FluentStyle.UiFontSemibold : FluentStyle.UiFont, item, selected ? theme.AccentForegroundColor : theme.ForegroundColor, Centered);
    }
}
