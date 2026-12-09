// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;

namespace LibreHardwareMonitor.Windows.Forms.Utilities.History;

/// <summary>What the system reported next to the sensor values of one sample.</summary>
public struct SampleContext
{
    /// <summary>Seconds since the last keyboard or mouse input (gamepads are not seen by Windows here).</summary>
    public uint IdleSeconds;

    public HistoryFlags Power;
    public bool Fullscreen;
    public int ForegroundPid;
}

/// <summary>
/// Aggregates the samples of the current minute: min, average and max per channel (NaN readings are skipped, never
/// compared), the real seconds spent above the fixed thresholds, the shortest user idle time and the process in front
/// most often. Allocation free once created.
/// </summary>
public sealed class HistoryBucketBuilder
{
    private readonly float[] _min = new float[HistoryChannels.Count];
    private readonly float[] _max = new float[HistoryChannels.Count];
    private readonly double[] _sum = new double[HistoryChannels.Count];
    private readonly int[] _count = new int[HistoryChannels.Count];
    private readonly float[] _stats = new float[HistoryChannels.Count * 3];
    private readonly Dictionary<int, int> _foreground = new();

    private double _cpuAbove;
    private double _gpuAbove;
    private double _hotSpotAbove;
    private uint _minIdle;
    private int _samples;
    private HistoryFlags _flags;

    public HistoryBucketBuilder() => Begin(-1, HistoryFlags.None);

    /// <summary>Start of the minute being aggregated, in Unix seconds; -1 before the first sample.</summary>
    public long MinuteUnix { get; private set; }

    public int Samples => _samples;

    public HistoryFlags Flags => _flags;

    public void Begin(long minuteUnix, HistoryFlags flags)
    {
        MinuteUnix = minuteUnix;
        _flags = flags;
        _samples = 0;
        _cpuAbove = _gpuAbove = _hotSpotAbove = 0;
        _minIdle = uint.MaxValue;
        _foreground.Clear();
        for (int i = 0; i < HistoryChannels.Count; i++)
        {
            _min[i] = float.NaN;
            _max[i] = float.NaN;
            _sum[i] = 0;
            _count[i] = 0;
        }
    }

    public void AddFlags(HistoryFlags flags) => _flags |= flags;

    /// <param name="values">One value per channel; NaN when the channel had no reading.</param>
    /// <param name="seconds">Real time since the previous sample, credited to the "time above" counters.</param>
    public void Add(float[] values, double seconds, in SampleContext context)
    {
        _samples++;
        for (int i = 0; i < HistoryChannels.Count; i++)
        {
            float v = values[i];
            if (float.IsNaN(v))
                continue;

            // Explicit comparisons: Math.Min/Max would turn the whole minute into NaN after one missing reading.
            if (_count[i] == 0 || v < _min[i])
                _min[i] = v;
            if (_count[i] == 0 || v > _max[i])
                _max[i] = v;

            _sum[i] += v;
            _count[i]++;
        }

        if (seconds > 0)
        {
            if (values[(int)HistoryChannel.CpuTemp] >= HistoryChannels.CpuTempThreshold)
                _cpuAbove += seconds;
            if (values[(int)HistoryChannel.GpuTemp] >= HistoryChannels.GpuTempThreshold)
                _gpuAbove += seconds;
            if (values[(int)HistoryChannel.GpuHotSpot] >= HistoryChannels.GpuHotSpotThreshold)
                _hotSpotAbove += seconds;
        }

        if (context.IdleSeconds < _minIdle)
            _minIdle = context.IdleSeconds;

        _flags |= context.Power;
        if (context.Fullscreen)
            _flags |= HistoryFlags.Fullscreen;

        if (context.ForegroundPid > 0)
            _foreground[context.ForegroundPid] = _foreground.TryGetValue(context.ForegroundPid, out int n) ? n + 1 : 1;
    }

    /// <summary>Process id most often in front during the minute; 0 when none was seen.</summary>
    public int DominantForegroundPid()
    {
        int best = 0;
        int bestCount = 0;
        foreach (KeyValuePair<int, int> pair in _foreground)
        {
            if (pair.Value > bestCount)
            {
                best = pair.Key;
                bestCount = pair.Value;
            }
        }

        return best;
    }

    /// <summary>Average of a channel over the minute so far; NaN when it had no reading.</summary>
    public float Average(HistoryChannel channel)
    {
        int i = (int)channel;
        return _count[i] == 0 ? float.NaN : (float)(_sum[i] / _count[i]);
    }

    /// <summary>Writes the minute as a record (see <see cref="HistoryFormat" />).</summary>
    public void Encode(Span<byte> record, ushort foreground)
    {
        for (int i = 0; i < HistoryChannels.Count; i++)
        {
            _stats[i * 3] = _min[i];
            _stats[(i * 3) + 1] = _count[i] == 0 ? float.NaN : (float)(_sum[i] / _count[i]);
            _stats[(i * 3) + 2] = _max[i];
        }

        int idle = _minIdle == uint.MaxValue ? 0 : (int)Math.Min(_minIdle, ushort.MaxValue);
        HistoryFormat.WriteRecord(record, MinuteUnix, _samples, _flags, foreground, idle,
            Seconds(_cpuAbove), Seconds(_gpuAbove), Seconds(_hotSpotAbove), _stats);
    }

    // A sample interval can straddle the minute boundary; a minute never holds more than 60 seconds.
    private static int Seconds(double value) => (int)Math.Round(Math.Min(60.0, value));
}
