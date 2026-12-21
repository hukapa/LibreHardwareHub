// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI.Statistics;

/// <summary>
/// The dates of the statistics page: quick periods, a calendar for one day or an interval, and two arrows that walk to the
/// previous or the next dates with data.
/// </summary>
public sealed class PeriodSelector : Panel, IThemedControl
{
    private static readonly HistoryPeriod[] Quick = { HistoryPeriod.LastHour, HistoryPeriod.Today, HistoryPeriod.Yesterday, HistoryPeriod.Days7, HistoryPeriod.Days14, HistoryPeriod.Days30 };

    private readonly ToolbarRow _row;
    private readonly SegmentedBar _quick = new() { AccessibleName = "Período" };
    private readonly FluentButton _calendar;
    private readonly FluentButton _previous;
    private readonly FluentButton _next;
    private readonly List<HistoryPeriod> _offered = new();
    private HashSet<DateTime> _recorded = new();

    public PeriodSelector()
    {
        Height = LogicalToDeviceUnits(44);
        _quick.SelectionChanged += (_, _) => Choose(_offered[_quick.SelectedIndex]);
        _previous = PageMetrics.FitButton(new FluentButton { Text = "<", AccessibleName = "Datas anteriores" });
        _previous.Click += (_, _) => Step(-1);
        _next = PageMetrics.FitButton(new FluentButton { Text = ">", AccessibleName = "Datas seguintes" });
        _next.Click += (_, _) => Step(1);
        _calendar = PageMetrics.FitButton(new FluentButton { Text = "Escolher datas..." });
        _calendar.Click += (_, _) => RangeCalendar.Open(_calendar, _recorded, Range, Choose);
        _row = new ToolbarRow { Dock = DockStyle.Top, Height = LogicalToDeviceUnits(32) };
        _row.Controls.AddRange(new Control[] { _quick, _calendar, _previous, _next });
        Controls.Add(_row);
    }

    /// <summary>Raised when the user chooses other dates.</summary>
    public event EventHandler RangeChanged;

    public HistoryRange Range { get; private set; } = HistoryPeriod.Days7;

    /// <summary>Refreshes what can be chosen: periods inside the retention and the days that have data.</summary>
    public void Update(int retentionDays, HashSet<DateTime> recorded)
    {
        _recorded = recorded;
        List<HistoryPeriod> offered = Quick.Where(p => ((HistoryRange)p).DayCount <= retentionDays).ToList();
        if (!offered.SequenceEqual(_offered))
        {
            _offered.Clear();
            _offered.AddRange(offered);
            if (Range.Period != HistoryPeriod.Custom && !_offered.Contains(Range.Period))
                Range = _offered[^1];

            _quick.SetItems(_offered.ConvertAll(ShortLabel).ToArray(), _offered.IndexOf(Range.Period));
        }

        Sync();
    }

    public void ApplyTheme(Theme theme)
    {
        BackColor = theme.BackgroundColor;
        _row.ApplyTheme(theme);
    }

    private static string ShortLabel(HistoryPeriod period) => period switch
    {
        HistoryPeriod.LastHour => "Última hora",
        HistoryPeriod.Today => "Hoje",
        HistoryPeriod.Yesterday => "Ontem",
        _ => $"{((HistoryRange)period).DayCount} dias"
    };

    private void Choose(HistoryRange range)
    {
        Range = range;
        Sync();
        RangeChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Sync()
    {
        _quick.SelectedIndex = _offered.IndexOf(Range.Period);
        bool custom = Range.Period == HistoryPeriod.Custom;
        string text = custom ? Range.Label : "Escolher datas...";
        if (_calendar.Text != text)
        {
            _calendar.Text = text;
            PageMetrics.FitButton(_calendar);
        }

        _calendar.IsActive = custom;
        _previous.Enabled = Target(-1) != null;
        _next.Enabled = Target(1) != null;
        _row.PerformLayout();
    }

    private void Step(int direction)
    {
        if (Target(direction) is { } range)
            Choose(range);
    }

    // One day walks to the nearest day with data; an interval moves by its own length while there is data there.
    private HistoryRange? Target(int direction)
    {
        DateTime today = DateTime.Today;
        (DateTime first, DateTime last) = Range.Period switch
        {
            HistoryPeriod.Custom => (Range.FirstDay, Range.LastDay),
            HistoryPeriod.Yesterday => (today.AddDays(-1), today.AddDays(-1)),
            HistoryPeriod.Today or HistoryPeriod.LastHour => (today, today),
            _ => (today.AddDays(1 - Range.DayCount), today)
        };

        if (first == last)
        {
            List<DateTime> days = _recorded.Where(d => direction < 0 ? d < first : d > first && d <= today).ToList();
            if (days.Count == 0)
                return null;

            DateTime day = direction < 0 ? days.Max() : days.Min();
            return HistoryRange.Days(day, day);
        }

        int length = (int)Math.Round((last - first).TotalDays) + 1;
        DateTime from = first.AddDays(direction * length);
        DateTime to = last.AddDays(direction * length);
        if (to > today)
            (from, to) = (today.AddDays(1 - length), today);

        return to != last && _recorded.Any(d => d >= from && d <= to) ? HistoryRange.Days(from, to) : null;
    }
}
