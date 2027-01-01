// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;

namespace LibreHardwareMonitor.Windows.Forms.UI.Controls;

/// <summary>One line of a <see cref="SuggestionList" />: what it is, a few words about it and where it is.</summary>
public sealed record Suggestion(Image Icon, string Title, string Detail, string Place);

/// <summary>
/// Suggestions under a search field, over the page. Never takes the keyboard: the field keeps it and moves the selection with
/// <see cref="HandleKey" />. Closes by itself with a click anywhere else.
/// </summary>
public sealed class SuggestionList : Control, IThemedControl, IMessageFilter
{
    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_RBUTTONDOWN = 0x0204;
    private const int WM_NCLBUTTONDOWN = 0x00A1;
    private const int ItemLogicalHeight = 48;
    private const int PadLogical = 4;
    private const int PlaceLogicalWidth = 120;

    private readonly Control _field;
    private readonly string _emptyText;
    private IReadOnlyList<Suggestion> _items = Array.Empty<Suggestion>();
    private int _selected;

    public SuggestionList(Control field, string emptyText)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        SetStyle(ControlStyles.Selectable, false);
        _field = field;
        _emptyText = emptyText;
        AccessibleRole = AccessibleRole.List;
        Visible = false;
    }

    /// <summary>Raised with the position of the suggestion the user took.</summary>
    public event Action<int> Chosen;

    public bool IsOpen { get; private set; }

    private int Pad => LogicalToDeviceUnits(PadLogical);

    private int ItemHeight => LogicalToDeviceUnits(ItemLogicalHeight);

    /// <summary>Shows these suggestions, the first one selected; without any, says that nothing was found.</summary>
    public void Open(IReadOnlyList<Suggestion> items)
    {
        _items = items;
        _selected = 0;
        Cursor = items.Count > 0 ? Cursors.Hand : Cursors.Default;
        Height = (Math.Max(1, items.Count) * ItemHeight) + (Pad * 2);
        AnnounceSelection();
        Invalidate();
        if (IsOpen)
            return;

        IsOpen = true;
        Application.AddMessageFilter(this);
        BringToFront();
        Visible = true;
    }

    public void Close()
    {
        if (!IsOpen)
            return;

        IsOpen = false;
        Application.RemoveMessageFilter(this);
        Visible = false;
    }

    /// <summary>Uses a key pressed in the field; false when it means nothing here.</summary>
    public bool HandleKey(Keys key)
    {
        if (!IsOpen)
            return false;

        switch (key)
        {
            case Keys.Down:
                Select(_selected + 1 < _items.Count ? _selected + 1 : 0);
                return true;
            case Keys.Up:
                Select(_selected > 0 ? _selected - 1 : Math.Max(0, _items.Count - 1));
                return true;
            case Keys.Enter:
                Choose(_selected);
                return true;
            default:
                return false;
        }
    }

    public void ApplyTheme(Theme theme) => Invalidate();

    public bool PreFilterMessage(ref Message m)
    {
        if (m.Msg is WM_LBUTTONDOWN or WM_RBUTTONDOWN or WM_NCLBUTTONDOWN && m.HWnd != Handle && !(FromHandle(m.HWnd) is { } target && (target == _field || _field.Contains(target))))
            Close();

        return false;
    }

    private void Select(int index)
    {
        if (index == _selected)
            return;

        _selected = index;
        AnnounceSelection();
        Invalidate();
    }

    private void AnnounceSelection() => AccessibleName = _items.Count > 0 ? _items[_selected].Title : _emptyText;

    private void Choose(int index)
    {
        if (index < 0 || index >= _items.Count)
            return;

        Close();
        Chosen?.Invoke(index);
    }

    private int HitTest(Point p)
    {
        int index = p.Y < Pad ? -1 : (p.Y - Pad) / ItemHeight;
        return index < _items.Count ? index : -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int index = HitTest(e.Location);
        if (index >= 0)
            Select(index);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left)
            Choose(HitTest(e.Location));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme theme = Theme.Current;
        Graphics g = e.Graphics;
        Color back = FluentComboBox.PopupBack(theme);
        g.Clear(back);
        using (Pen border = new(FluentComboBox.Border(theme)))
            g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);

        if (_items.Count == 0)
        {
            TextRenderer.DrawText(g, _emptyText, FluentStyle.UiFont, Rectangle.Inflate(ClientRectangle, -Pad * 3, -Pad), theme.MutedForegroundColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            return;
        }

        g.SmoothingMode = SmoothingMode.AntiAlias;
        int icon = LogicalToDeviceUnits(16);
        int place = LogicalToDeviceUnits(PlaceLogicalWidth);
        for (int i = 0; i < _items.Count; i++)
        {
            Suggestion item = _items[i];
            Rectangle bounds = new(Pad, Pad + (i * ItemHeight), Width - (Pad * 2), ItemHeight);
            if (i == _selected)
                FluentStyle.FillRounded(g, FluentStyle.Blend(back, theme.ForegroundColor, theme.IsDark ? 0.08 : 0.06), bounds, LogicalToDeviceUnits(FluentStyle.ControlCornerLogical));

            g.DrawImage(item.Icon, bounds.X + (Pad * 2), bounds.Y + ((bounds.Height - icon) / 2), icon, icon);

            TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            Rectangle right = new(bounds.Right - place - (Pad * 2), bounds.Y, place, bounds.Height);
            TextRenderer.DrawText(g, item.Place, FluentStyle.UiFontSmall, right, theme.MutedForegroundColor, flags | TextFormatFlags.Right | TextFormatFlags.VerticalCenter);

            int x = bounds.X + (Pad * 4) + icon;
            int width = Math.Max(0, right.X - x - Pad);
            int titleHeight = FluentStyle.UiFont.Height;
            int y = bounds.Y + ((bounds.Height - titleHeight - FluentStyle.UiFontSmall.Height) / 2);
            TextRenderer.DrawText(g, item.Title, FluentStyle.UiFont, new Rectangle(x, y, width, titleHeight), theme.ForegroundColor, flags);
            TextRenderer.DrawText(g, item.Detail, FluentStyle.UiFontSmall, new Rectangle(x, y + titleHeight, width, FluentStyle.UiFontSmall.Height), theme.MutedForegroundColor, flags);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            Close();

        base.Dispose(disposing);
    }
}
