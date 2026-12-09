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
/// read once ("before"); when it is confirmed, it is read again ("after") and the three processes that used the most of
/// what the rule is about (CPU time between the two pictures, private memory or I/O) are written with the incident,
/// plus the application in front. Process names are read from the kernel's list only; no process is ever opened.
/// </summary>
public sealed partial class TelemetryHistoryService
{
    private const int TopProcesses = 3;

    private RuleEvaluator _rules;
    private ProcessSnapshot _processes;
    private readonly List<RuleEvent> _events = new();
    private readonly List<ProcessSample> _before = new();
    private readonly List<ProcessSample> _after = new();
    private readonly Dictionary<(int, long), ProcessSample> _beforeIndex = new();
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
        Write(() => IncidentLog.AppendEnd(_store, incident));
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

    // Top processes of the "after" picture by the rule's dimension. Names are read before the next query.
    private void Rank(RuleDimension dimension, double elapsed, List<IncidentProcess> result)
    {
        _beforeIndex.Clear();
        foreach (ProcessSample p in _before)
            _beforeIndex[(p.Pid, p.CreateTime)] = p;

        Span<int> top = stackalloc int[TopProcesses];
        Span<double> score = stackalloc double[TopProcesses];
        top.Fill(-1);
        for (int i = 0; i < _after.Count; i++)
        {
            ProcessSample p = _after[i];
            double value = Score(dimension, p, elapsed);
            for (int slot = 0; slot < TopProcesses; slot++)
            {
                if (top[slot] >= 0 && value <= score[slot])
                    continue;

                for (int k = TopProcesses - 1; k > slot; k--)
                {
                    top[k] = top[k - 1];
                    score[k] = score[k - 1];
                }

                top[slot] = i;
                score[slot] = value;
                break;
            }
        }

        string unit = dimension switch { RuleDimension.Memory => "MB", RuleDimension.Io => "MB/s", _ => "% CPU" };
        double minimum = dimension == RuleDimension.Memory ? 1 : 0.5;
        for (int slot = 0; slot < TopProcesses; slot++)
        {
            if (top[slot] < 0 || score[slot] < minimum)
                break;

            string name = _processes.NameOf(_after[top[slot]]);
            if (name != null)
                result.Add(new IncidentProcess(name, (float)Math.Round(score[slot], 1), unit));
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
