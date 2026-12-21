// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;

namespace LibreHardwareMonitor.Windows.Forms.Utilities.History;

/// <summary>Minutes one program spent in front and the average of every channel during them.</summary>
public sealed class AppUsage
{
    private readonly double[] _sum = new double[HistoryChannels.Count];
    private readonly int[] _count = new int[HistoryChannels.Count];
    private readonly float[] _max = new float[HistoryChannels.Count];

    private AppUsage(string executable) => Executable = executable;

    public string Executable { get; }
    public string Name => DisplayName(Executable);
    public int Minutes { get; private set; }

    public float Avg(HistoryChannel channel) => _count[(int)channel] == 0 ? float.NaN : (float)(_sum[(int)channel] / _count[(int)channel]);

    public float Max(HistoryChannel channel) => _count[(int)channel] == 0 ? float.NaN : _max[(int)channel];

    /// <summary>Minutes in which the channel had a reading while the program was in front.</summary>
    public int MinutesOf(HistoryChannel channel) => _count[(int)channel];

    /// <summary>Executable name without its extension ("RocketLeague").</summary>
    public static string DisplayName(string executable) =>
        executable != null && executable.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? executable[..^4] : executable;

    /// <summary>Programs by time in front, most used first. The lock screen is not a program anyone uses.</summary>
    public static List<AppUsage> Collect(List<HistoryBucket> buckets)
    {
        Dictionary<string, AppUsage> apps = new(StringComparer.OrdinalIgnoreCase);
        foreach (HistoryBucket b in buckets)
        {
            if (string.IsNullOrEmpty(b.Foreground) || b.Foreground.Equals("LockApp.exe", StringComparison.OrdinalIgnoreCase))
                continue;

            if (!apps.TryGetValue(b.Foreground, out AppUsage app))
                apps[b.Foreground] = app = new AppUsage(b.Foreground);

            app.Minutes++;
            for (int c = 0; c < HistoryChannels.Count; c++)
            {
                float avg = b.Avg((HistoryChannel)c);
                if (float.IsNaN(avg))
                    continue;

                app._max[c] = app._count[c] == 0 ? b.Max((HistoryChannel)c) : Math.Max(app._max[c], b.Max((HistoryChannel)c));
                app._sum[c] += avg;
                app._count[c]++;
            }
        }

        List<AppUsage> list = new(apps.Values);
        list.Sort((a, b) => b.Minutes.CompareTo(a.Minutes));
        return list;
    }
}
