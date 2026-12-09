// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;

namespace LibreHardwareMonitor.Windows.Forms.Utilities.History;

/// <summary>
/// The last minutes of raw samples, kept in memory only, for the immediate context of an incident or an export. Every
/// sample carries its own UTC time, so the real cadence (250 ms with the window open, 5 s in the tray) does not matter.
/// Pre-allocated once; nothing is allocated per sample.
/// </summary>
public sealed class SampleRing
{
    /// <summary>Samples older than this are not part of the context.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(5);

    // Enough for five minutes at the fastest update interval (250 ms).
    private const int Capacity = 1200;

    private readonly long[] _ticks = new long[Capacity];
    private readonly float[] _values = new float[Capacity * HistoryChannels.Count];
    private int _next;
    private int _count;

    public int Count => _count;

    public void Clear()
    {
        _next = 0;
        _count = 0;
    }

    public void Add(DateTime utc, float[] values)
    {
        _ticks[_next] = utc.Ticks;
        Array.Copy(values, 0, _values, _next * HistoryChannels.Count, HistoryChannels.Count);
        _next = (_next + 1) % Capacity;
        if (_count < Capacity)
            _count++;
    }

    /// <summary>
    /// Min, average and max of every channel (3 per channel, NaN when missing) over the samples of the last
    /// <see cref="Window" /> before <paramref name="nowUtc" />. Returns the number of samples used.
    /// </summary>
    public int Summarize(DateTime nowUtc, float[] stats)
    {
        long oldest = (nowUtc - Window).Ticks;
        int used = 0;
        for (int c = 0; c < HistoryChannels.Count; c++)
        {
            float min = float.NaN, max = float.NaN;
            double sum = 0;
            int n = 0;
            for (int k = 0; k < _count; k++)
            {
                int slot = ((_next - 1 - k) % Capacity + Capacity) % Capacity;
                if (_ticks[slot] < oldest)
                    break;

                float v = _values[(slot * HistoryChannels.Count) + c];
                if (c == 0)
                    used = k + 1;
                if (float.IsNaN(v))
                    continue;

                if (n == 0 || v < min)
                    min = v;
                if (n == 0 || v > max)
                    max = v;
                sum += v;
                n++;
            }

            stats[c * 3] = min;
            stats[(c * 3) + 1] = n == 0 ? float.NaN : (float)(sum / n);
            stats[(c * 3) + 2] = max;
        }

        return used;
    }
}
