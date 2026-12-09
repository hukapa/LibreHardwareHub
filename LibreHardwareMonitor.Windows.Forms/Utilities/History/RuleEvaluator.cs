// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;

namespace LibreHardwareMonitor.Windows.Forms.Utilities.History;

public enum RuleEventKind
{
    /// <summary>The condition started to hold: the moment to take the "before" picture of the processes.</summary>
    Candidate,

    /// <summary>The condition held for the rule's whole sustain time: an incident starts.</summary>
    Confirmed,

    /// <summary>The incident is over (or the data stopped: sleep, gap, end of the period).</summary>
    Ended
}

public readonly struct RuleEvent
{
    public RuleEvent(TelemetryRule rule, RuleEventKind kind, float peak, double seconds)
    {
        Rule = rule;
        Kind = kind;
        Peak = peak;
        Seconds = seconds;
    }

    public TelemetryRule Rule { get; }
    public RuleEventKind Kind { get; }

    /// <summary>Worst value of the incident so far (highest, or lowest for <see cref="TelemetryRule.LowerIsWorse" />).</summary>
    public float Peak { get; }

    /// <summary>Seconds the condition has held, sustain time included.</summary>
    public double Seconds { get; }
}

/// <summary>
/// Runs <see cref="TelemetryRuleCatalog.All" /> over a stream of inputs, counting real seconds (not samples), so the
/// same thresholds work at one sample a second, at one every five in the tray, or at one per minute over the history.
/// Also learns the reference clocks of the throttling rules: the highest clock seen under heavy load while cool.
/// </summary>
public sealed class RuleEvaluator
{
    private readonly State[] _states;
    private float _cpuReference = float.NaN;
    private float _gpuReference = float.NaN;

    public RuleEvaluator()
    {
        _states = new State[TelemetryRuleCatalog.All.Count];
        for (int i = 0; i < _states.Length; i++)
            _states[i] = new State();
    }

    /// <summary>True while a rule is holding (candidate or open incident): the "before" picture is still needed.</summary>
    public bool Busy
    {
        get
        {
            foreach (State s in _states)
            {
                if (s.Holding > 0 || s.Active)
                    return true;
            }

            return false;
        }
    }

    /// <summary>Evaluates every rule once and appends what happened to <paramref name="events" /> (cleared first).</summary>
    public void Evaluate(RuleInput input, List<RuleEvent> events)
    {
        events.Clear();
        Learn(input);
        input = input with { CpuReferenceClock = _cpuReference, GpuReferenceClock = _gpuReference };

        IReadOnlyList<TelemetryRule> rules = TelemetryRuleCatalog.All;
        for (int i = 0; i < rules.Count; i++)
        {
            TelemetryRule rule = rules[i];
            State s = _states[i];
            if (s.Active)
                Continue(rule, s, input, events);
            else
                Watch(rule, s, input, events);
        }
    }

    /// <summary>The data stops (sleep, gap in the history, end of a period): open incidents end, candidates are dropped.</summary>
    public void Reset(List<RuleEvent> events)
    {
        events.Clear();
        IReadOnlyList<TelemetryRule> rules = TelemetryRuleCatalog.All;
        for (int i = 0; i < rules.Count; i++)
        {
            State s = _states[i];
            if (s.Active)
                events.Add(new RuleEvent(rules[i], RuleEventKind.Ended, s.Peak, s.Held));

            s.Clear();
        }
    }

    private static void Watch(TelemetryRule rule, State s, RuleInput input, List<RuleEvent> events)
    {
        if (s.Cooldown > 0)
        {
            s.Cooldown -= input.Seconds;
            s.Holding = 0;
            return;
        }

        if (!rule.Start(input))
        {
            s.Holding = 0;
            s.Peak = float.NaN;
            return;
        }

        if (s.Holding == 0)
            events.Add(new RuleEvent(rule, RuleEventKind.Candidate, float.NaN, 0));

        // The first sample of a condition counts as an instant (at least a tick) so a 0-second step still marks it.
        s.Holding += Math.Max(input.Seconds, 0.001);
        s.Peak = Worst(rule, s.Peak, rule.Value(input));
        if (s.Holding < rule.SustainSeconds)
            return;

        s.Active = true;
        s.Held = s.Holding;
        s.Grace = 0;
        events.Add(new RuleEvent(rule, RuleEventKind.Confirmed, s.Peak, s.Held));
    }

    private static void Continue(TelemetryRule rule, State s, RuleInput input, List<RuleEvent> events)
    {
        if (rule.Stay(input))
        {
            s.Held += input.Seconds;
            s.Grace = 0;
            s.Peak = Worst(rule, s.Peak, rule.Value(input));
            return;
        }

        s.Grace += input.Seconds;
        if (s.Grace < TelemetryRuleCatalog.ReleaseSeconds)
            return;

        events.Add(new RuleEvent(rule, RuleEventKind.Ended, s.Peak, s.Held));
        s.Clear();
        s.Cooldown = TelemetryRuleCatalog.CooldownSeconds;
    }

    private void Learn(RuleInput input)
    {
        float cpuClock = input[HistoryChannel.CpuClock];
        if (input[HistoryChannel.CpuLoad] >= 80 && input[HistoryChannel.CpuTemp] < input.Limits.CpuHot - 15 && cpuClock > 0)
            _cpuReference = float.IsNaN(_cpuReference) ? cpuClock : Math.Max(_cpuReference, cpuClock);

        float gpuClock = input[HistoryChannel.GpuClock];
        if (input[HistoryChannel.GpuLoad] >= 90 && input[HistoryChannel.GpuTemp] < input.Limits.GpuHot - 15 && gpuClock > 0)
            _gpuReference = float.IsNaN(_gpuReference) ? gpuClock : Math.Max(_gpuReference, gpuClock);
    }

    private static float Worst(TelemetryRule rule, float current, float value)
    {
        if (float.IsNaN(value))
            return current;
        if (float.IsNaN(current))
            return value;

        return rule.LowerIsWorse ? Math.Min(current, value) : Math.Max(current, value);
    }

    private sealed class State
    {
        public double Holding;
        public double Held;
        public double Grace;
        public double Cooldown;
        public float Peak = float.NaN;
        public bool Active;

        public void Clear()
        {
            Holding = Held = Grace = Cooldown = 0;
            Peak = float.NaN;
            Active = false;
        }
    }
}
