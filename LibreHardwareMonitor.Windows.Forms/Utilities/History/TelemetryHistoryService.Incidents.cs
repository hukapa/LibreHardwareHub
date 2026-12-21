// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace LibreHardwareMonitor.Windows.Forms.Utilities.History;

/// <summary>
/// Live incident detection: every sample goes through the rule catalog. When a rule starts to hold, the process list is
/// read once ("before"); when it is confirmed, it is read again ("after") and the three programs that used the most of
/// what the rule is about (CPU time between the two pictures, private memory or I/O) are written with the incident,
/// plus the application in front. Process names are read from the kernel's list only; no process is ever opened.
/// </summary>
public sealed partial class TelemetryHistoryService
{
    private const int TopProcesses = 3;

    // Written with every incident, so it can be read later without crossing it with the minutes.
    private static readonly HistoryChannel[] ContextChannels =
    {
        HistoryChannel.CpuTemp, HistoryChannel.CpuLoad, HistoryChannel.GpuTemp, HistoryChannel.GpuLoad,
        HistoryChannel.RamPercent, HistoryChannel.CommitPercent, HistoryChannel.DiskActivity, HistoryChannel.Fps
    };

    private RuleEvaluator _rules;
    private ProcessSnapshot _processes;
    private readonly List<RuleEvent> _events = new();
    private readonly List<ProcessSample> _before = new();
    private readonly List<ProcessSample> _after = new();
    private readonly Dictionary<(int, long), ProcessSample> _beforeIndex = new();
    private readonly Dictionary<string, (double Value, int Count)> _programs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, HistoryIncident> _open = new();
    private long _beforeTimestamp;

    /// <summary>Incidents that started between two instants (from the daily JSON lines files).</summary>
    public List<HistoryIncident> ReadIncidents(DateTime fromUtc, DateTime toUtc)
    {
        lock (_sync)
            return IncidentLog.Read(_store, fromUtc, toUtc);
    }

    private partial void OnSample(DateTime utc, double seconds, in SampleContext context)
    {
        _rules ??= new RuleEvaluator();
        _rules.Evaluate(new RuleInput(_sample, seconds, context.IdleSeconds, context.Fullscreen, _sampler.Limits), _events);

        foreach (RuleEvent e in _events)
        {
            switch (e.Kind)
            {
                case RuleEventKind.Candidate:
                    if (_includeProcessNames && _beforeTimestamp == 0)
                        Capture(_before, ref _beforeTimestamp);
                    break;
                case RuleEventKind.Confirmed:
                    Open(e, utc, context.ForegroundPid);
                    break;
                case RuleEventKind.Ended:
                    Close(e, utc);
                    break;
            }
        }

        if (_beforeTimestamp != 0 && !_rules.Busy)
        {
            _before.Clear();
            _beforeTimestamp = 0;
        }
    }

    private partial void ResetRules()
    {
        if (_rules == null)
            return;

        _rules.Reset(_events);
        DateTime utc = DateTime.UtcNow;
        foreach (RuleEvent e in _events)
            Close(e, utc);

        _before.Clear();
        _beforeTimestamp = 0;
    }

    // Turning the history off must not write anything: open incidents are dropped, not ended.
    private partial void ReleaseRules()
    {
        _rules = null;
        _processes?.Dispose();
        _processes = null;
        _events.Clear();
        _before.Clear();
        _after.Clear();
        _beforeIndex.Clear();
        _programs.Clear();
        _open.Clear();
        _beforeTimestamp = 0;
    }

    private partial string ResolveProcessName(int pid)
    {
        if (pid <= 0)
            return null;

        _processes ??= new ProcessSnapshot();
        return _processes.Query() ? _processes.FindName(pid) : null;
    }

    private void Open(RuleEvent e, DateTime utc, int foregroundPid)
    {
        HistoryIncident incident = new()
        {
            RuleId = e.Rule.Id,
            Severity = e.Rule.Severity,
            StartUtc = TruncateSeconds(utc.AddSeconds(-e.Seconds)),
            Peak = e.Peak,
            Unit = e.Rule.Unit,
            Message = e.Rule.Describe(e.Peak, e.Seconds)
        };

        foreach (HistoryChannel channel in ContextChannels)
        {
            if (!float.IsNaN(_sample[(int)channel]))
                incident.Context[channel] = _sample[(int)channel];
        }

        if (_includeProcessNames)
        {
            long previous = _beforeTimestamp;
            long now = 0;
            Capture(_after, ref now);
            double elapsed = previous == 0 ? 0 : Stopwatch.GetElapsedTime(previous, now).TotalSeconds;
            Rank(e.Rule.Dimension, elapsed, incident.Processes);

            // Read last: it queries the list again, which invalidates the names of the "after" picture.
            incident.Foreground = ResolveProcessName(foregroundPid);

            // The "after" picture is the "before" of a rule confirmed later in the same episode.
            _before.Clear();
            _before.AddRange(_after);
            _beforeTimestamp = now;
        }

        _open[incident.RuleId] = incident;
        Write(() => IncidentLog.AppendStart(_store, incident));
    }

    private void Close(RuleEvent e, DateTime utc)
    {
        if (!_open.Remove(e.Rule.Id, out HistoryIncident incident))
            return;

        incident.EndUtc = utc;
        incident.Peak = e.Peak;
        incident.Message = e.Rule.Describe(e.Peak, (utc - incident.StartUtc).TotalSeconds);

        // Nobody stood out in the seconds before the confirmation: ranked again over the whole incident.
        bool late = _includeProcessNames && incident.Processes.Count == 0 && _beforeTimestamp != 0;
        if (late)
        {
            long now = 0;
            Capture(_after, ref now);
            Rank(e.Rule.Dimension, Stopwatch.GetElapsedTime(_beforeTimestamp, now).TotalSeconds, incident.Processes);
        }

        Write(() => IncidentLog.AppendEnd(_store, incident, late));
    }

    private void Capture(List<ProcessSample> target, ref long timestamp)
    {
        _processes ??= new ProcessSnapshot();
        if (_processes.Query())
            _processes.CopyTo(target);
        else
            target.Clear();

        timestamp = Stopwatch.GetTimestamp();
    }

    // Top programs of the "after" picture by the rule's dimension, adding up the processes of the same executable (a
    // browser or an editor runs dozens of them). Names are read before the next query.
    private void Rank(RuleDimension dimension, double elapsed, List<IncidentProcess> result)
    {
        _beforeIndex.Clear();
        foreach (ProcessSample p in _before)
            _beforeIndex[(p.Pid, p.CreateTime)] = p;

        _programs.Clear();
        foreach (ProcessSample p in _after)
        {
            double value = Score(dimension, p, elapsed);
            if (value <= 0 || _processes.NameOf(p) is not { Length: > 0 } name)
                continue;

            _programs.TryGetValue(name, out (double Value, int Count) sum);
            _programs[name] = (sum.Value + value, sum.Count + 1);
        }

        (string unit, double minimum) = dimension switch
        {
            RuleDimension.Memory => ("MB", 1),
            RuleDimension.Io => ("MB/s", 0.05),
            _ => ("% CPU", 0.5)
        };

        while (result.Count < TopProcesses)
        {
            string best = null;
            foreach (KeyValuePair<string, (double Value, int Count)> pair in _programs)
            {
                if (pair.Value.Value >= minimum && (best == null || pair.Value.Value > _programs[best].Value))
                    best = pair.Key;
            }

            if (best == null)
                break;

            _programs.Remove(best, out (double Value, int Count) top);
            result.Add(new IncidentProcess(best, (float)Math.Round(top.Value, dimension == RuleDimension.Io ? 2 : 1), unit, top.Count));
        }
    }

    private double Score(RuleDimension dimension, in ProcessSample p, double elapsed)
    {
        if (dimension == RuleDimension.Memory)
            return p.PrivateBytes / (1024.0 * 1024.0);

        // CPU and I/O are rates between the two pictures; without a usable "before" nothing can be ranked.
        if (elapsed < 1 || !_beforeIndex.TryGetValue((p.Pid, p.CreateTime), out ProcessSample before))
            return 0;

        if (dimension == RuleDimension.Io)
            return Math.Max(0, p.IoBytes - before.IoBytes) / (1024.0 * 1024.0) / elapsed;

        return Math.Max(0, p.CpuTime100ns - before.CpuTime100ns) / 1e7 / elapsed / Environment.ProcessorCount * 100;
    }

    private static void Write(Action write)
    {
        try
        {
            write();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A full or read-only disk loses this incident line only.
        }
    }

    private static DateTime TruncateSeconds(DateTime utc) => new(utc.Ticks - (utc.Ticks % TimeSpan.TicksPerSecond), DateTimeKind.Utc);
}
