// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;

namespace LibreHardwareMonitor.Windows.Forms.UI.Overlay;

/// <summary>
/// Alignment lines along one axis. Something being dragged sticks to the nearest one: its two edges to edge lines, its
/// middle to centre lines.
/// </summary>
internal sealed class SnapAxis
{
    private readonly List<int> _edges = new();
    private readonly List<int> _centers = new();

    public void Clear()
    {
        _edges.Clear();
        _centers.Clear();
    }

    public void AddEdge(int position) => _edges.Add(position);

    public void AddCenter(int position) => _centers.Add(position);

    /// <summary>Adds the edges and the middle of something that stays still.</summary>
    public void AddSpan(int start, int size)
    {
        AddEdge(start);
        AddEdge(start + size);
        AddCenter(start + (size / 2));
    }

    /// <summary>Position to use for something of <paramref name="size" /> dragged to <paramref name="position" />.</summary>
    /// <param name="guide">The line it stuck to, or null when it moves freely.</param>
    public int Snap(int position, int size, int tolerance, out int? guide)
    {
        int best = position;
        int distance = tolerance + 1;
        int? line = null;

        foreach (int edge in _edges)
        {
            Try(edge, edge);
            Try(edge - size, edge);
        }

        foreach (int center in _centers)
            Try(center - (size / 2), center);

        guide = line;
        return best;

        void Try(int candidate, int at)
        {
            if (Math.Abs(candidate - position) >= distance)
                return;

            distance = Math.Abs(candidate - position);
            best = candidate;
            line = at;
        }
    }
}
