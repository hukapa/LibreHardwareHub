// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities;

namespace LibreHardwareMonitor.Windows.Forms.UI.Updates;

/// <summary>Versions of the release notes window, newest first; click, Up/Down, Home and End choose one. As tall as its content.</summary>
public sealed class VersionList : Control, IThemedControl
{
    private const int RowLogicalHeight = 52;
    private const TextFormatFlags Flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-PT");

    private readonly List<(string Version, string Date, string State)> _rows = new();
    private int _selected = -1;
    private int _hover = -1;

    public VersionList()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.List;
        AccessibleName = "Versões";
    }

    public event EventHandler SelectionChanged;

    public int SelectedIndex => _selected;

    public int RowHeight => LogicalToDeviceUnits(RowLogicalHeight);

    public void SetEntries(List<ReleaseNoteEntry> entries, int selected)
    {
        _rows.Clear();
        foreach (ReleaseNoteEntry entry in entries)
            _rows.Add((entry.Version, entry.Date?.ToString("d MMM yyyy", Pt) ?? string.Empty, StateOf(entry)));

        Height = Math.Max(1, _rows.Count * RowHeight);
        _selected = -1;
        Select(selected);
        Invalidate();
    }

    /// <summary>"Instalada" for the running version, "Nova" for the ones after it, empty for the rest.</summary>
    public static string StateOf(ReleaseNoteEntry entry)
    {
        int order = AppUpdater.ParseVersion(entry.Version)?.CompareTo(AppUpdater.ParseVersion(AppInfo.Version)) ?? -1;
        return order == 0 ? "Instalada" : order > 0 ? "Nova" : string.Empty;
    }

    public void Select(int index)
    {
        if (index < 0 || index >= _rows.Count || index == _selected)
            return;

        _selected = index;
        Invalidate();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ApplyTheme(Theme theme)
    {
        BackColor = theme.BackgroundColor;
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int hover = e.Y / RowHeight;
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
        Select(e.Y / RowHeight);
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down or Keys.Home or Keys.End || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        int target = e.KeyCode switch
        {
            Keys.Up => _selected - 1,
            Keys.Down => _selected + 1,
            Keys.Home => 0,
            Keys.End => _rows.Count - 1,
            _ => -1
        };
        if (target < 0)
            return;

        Select(target);
        e.Handled = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme theme = Theme.Current;
        Graphics g = e.Graphics;
        g.Clear(theme.BackgroundColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int pad = LogicalToDeviceUnits(14);
        int nameHeight = FluentStyle.UiFontSemibold.Height;
        int dateHeight = FluentStyle.UiFontSmall.Height;
        for (int i = 0; i < _rows.Count; i++)
        {
            Rectangle row = new(0, i * RowHeight, Width, RowHeight - LogicalToDeviceUnits(4));
            if (!e.ClipRectangle.IntersectsWith(row))
                continue;

            bool selected = i == _selected;
            if (selected || i == _hover)
                FluentStyle.FillRounded(g, FluentStyle.Blend(theme.BackgroundColor, selected ? theme.AccentColor : theme.ForegroundColor, selected ? 0.14 : 0.05), row, LogicalToDeviceUnits(6));

            if (selected)
            {
                int bar = LogicalToDeviceUnits(20);
                FluentStyle.FillRounded(g, theme.AccentColor, new RectangleF(1, row.Y + ((row.Height - bar) / 2f), LogicalToDeviceUnits(3), bar), LogicalToDeviceUnits(3) / 2f);
            }

            (string version, string date, string state) = _rows[i];
            int y = row.Y + ((row.Height - nameHeight - dateHeight) / 2);
            TextRenderer.DrawText(g, version, FluentStyle.UiFontSemibold, new Rectangle(pad, y, Width - (pad * 2), nameHeight), theme.ForegroundColor, Flags);
            TextRenderer.DrawText(g, date, FluentStyle.UiFontSmall, new Rectangle(pad, y + nameHeight, Width - (pad * 2), dateHeight), theme.MutedForegroundColor, Flags);
            if (state.Length > 0)
            {
                TextRenderer.DrawText(g, state, FluentStyle.UiFontSmallBold, new Rectangle(pad, row.Y, Width - (pad * 2), row.Height), state == "Nova" ? theme.StateCoolColor : theme.AccentColor,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            }
        }
    }
}
