// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace LibreHardwareMonitor.Windows.Forms.UI.Controls;

/// <summary>
/// Optional contract for <see cref="WrapGrid" /> children that know their height for a given width.
/// Such items are stretched to the height of their row and may ask for a row of their own.
/// </summary>
public interface IWrapGridItem
{
    /// <summary>True when the item wants the full width of the grid (a row for itself).</summary>
    bool FullRow { get; }

    /// <summary>Natural height of the item when it is <paramref name="width" /> pixels wide.</summary>
    int HeightForWidth(int width);
}

/// <summary>
/// Responsive grid: as many equal-width columns as fit <see cref="MinColumnWidth" />; each row is as tall
/// as its tallest child. Sizes itself to its content.
/// </summary>
public sealed class WrapGrid : StackPanel
{
    private readonly List<Control> _row = new();
    private readonly List<Control> _single = new();

    /// <summary>Minimum column width in logical units.</summary>
    public int MinColumnWidth { get; set; } = 320;

    /// <summary>
    /// Uses fewer, wider columns when that takes no extra row, so the last row is as full as possible (six cards in a
    /// space for four become 3 + 3 instead of 4 + 2). Only for grids whose items have all the same weight.
    /// </summary>
    public bool BalanceRows { get; set; }

    /// <summary>Width of one column for the current grid width.</summary>
    public int ColumnWidth { get; private set; }

    protected override void OnLayout(LayoutEventArgs e)
    {
        int gap = LogicalToDeviceUnits(Gap);
        int width = Math.Max(0, ClientSize.Width - Padding.Horizontal);
        int minWidth = LogicalToDeviceUnits(MinColumnWidth);
        // Column count depends on the width only, so every group on a page shares the same card width
        // and a lone card does not stretch across the page.
        int columns = Math.Max(1, (width + gap) / (minWidth + gap));
        if (BalanceRows)
            columns = Balance(columns);
        ColumnWidth = Math.Max(0, (width - (gap * (columns - 1))) / columns);

        int y = Padding.Top;
        bool any = false;
        _row.Clear();
        foreach (Control c in Controls)
        {
            if (!c.Visible && Visible)
                continue;

            if (c is IWrapGridItem { FullRow: true })
            {
                if (_row.Count == columns)
                    y = PlaceRow(_row, y, gap, ref any, ColumnWidth);

                // Placed above the row being filled, so it never leaves a hole in a half-filled row.
                _single.Add(c);
                y = PlaceRow(_single, y, gap, ref any, width);
                continue;
            }

            if (_row.Count == columns)
                y = PlaceRow(_row, y, gap, ref any, ColumnWidth);

            _row.Add(c);
        }

        y = PlaceRow(_row, y, gap, ref any, ColumnWidth);

        FitHeight(y + Padding.Bottom, e);
    }

    // Fewest columns that keep the number of rows; the items of a single row share its whole width, except one alone, which
    // would be too wide to read.
    private int Balance(int columns)
    {
        int count = 0;
        foreach (Control c in Controls)
        {
            if ((c.Visible || !Visible) && c is not IWrapGridItem { FullRow: true })
                count++;
        }

        int rows = (count + columns - 1) / columns;
        return rows > 0 ? Math.Max(Math.Min(columns, 2), (count + rows - 1) / rows) : columns;
    }

    // Positions the pending row at y, clears it and returns the y after it.
    private int PlaceRow(List<Control> row, int y, int gap, ref bool any, int itemWidth)
    {
        if (row.Count == 0)
            return y;

        if (any)
            y += gap;

        // Width first: children that size themselves from their width recompute their height before it is read.
        int rowHeight = 0;
        foreach (Control c in row)
        {
            if (c.Width != itemWidth)
                c.Width = itemWidth;

            rowHeight = Math.Max(rowHeight, c is IWrapGridItem item ? item.HeightForWidth(itemWidth) : c.Height);
        }

        for (int i = 0; i < row.Count; i++)
        {
            Control c = row[i];
            c.SetBounds(Padding.Left + (i * (itemWidth + gap)), y, itemWidth, c is IWrapGridItem ? rowHeight : c.Height);
        }

        row.Clear();
        any = true;
        return y + rowHeight;
    }
}
