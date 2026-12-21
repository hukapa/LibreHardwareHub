// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Globalization;

namespace LibreHardwareMonitor.Windows.Forms.Utilities.History;

/// <summary>
/// What the statistics cover: one of the quick periods, or whole local days chosen in the calendar
/// (<see cref="HistoryPeriod.Custom" />, from <see cref="FirstDay" /> to <see cref="LastDay" /> inclusive).
/// </summary>
public readonly record struct HistoryRange(HistoryPeriod Period, DateTime FirstDay, DateTime LastDay)
{
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-PT");

    public static implicit operator HistoryRange(HistoryPeriod period) => new(period, default, default);

    /// <summary>Whole local days; the two ends can be given in any order.</summary>
    public static HistoryRange Days(DateTime first, DateTime last) =>
        first <= last ? new HistoryRange(HistoryPeriod.Custom, first.Date, last.Date) : new HistoryRange(HistoryPeriod.Custom, last.Date, first.Date);

    /// <summary>Number of days it spans (1 for the last hour and for a single day).</summary>
    public int DayCount => Period switch
    {
        HistoryPeriod.Days7 => 7,
        HistoryPeriod.Days14 => 14,
        HistoryPeriod.Days30 => 30,
        HistoryPeriod.Custom => (int)Math.Round((LastDay - FirstDay).TotalDays) + 1,
        _ => 1
    };

    /// <summary>Start and end in UTC for "now"; days start at local midnight and nothing ends in the future.</summary>
    public (DateTime From, DateTime To) Bounds(DateTime nowUtc)
    {
        DateTime today = nowUtc.ToLocalTime().Date;
        return Period switch
        {
            HistoryPeriod.LastHour => (nowUtc.AddHours(-1), nowUtc),
            HistoryPeriod.Today => (today.ToUniversalTime(), nowUtc),
            HistoryPeriod.Yesterday => (today.AddDays(-1).ToUniversalTime(), today.ToUniversalTime().AddSeconds(-1)),
            HistoryPeriod.Custom => (FirstDay.ToUniversalTime(), Earlier(LastDay.AddDays(1).ToUniversalTime().AddSeconds(-1), nowUtc)),
            _ => (today.AddDays(1 - DayCount).ToUniversalTime(), nowUtc)
        };
    }

    public string Label => Period switch
    {
        HistoryPeriod.LastHour => "Última hora",
        HistoryPeriod.Today => "Hoje",
        HistoryPeriod.Yesterday => "Ontem",
        HistoryPeriod.Custom => CustomLabel(),
        _ => $"Últimos {DayCount} dias"
    };

    private string CustomLabel()
    {
        if (FirstDay == LastDay)
            return FirstDay.ToString("dddd, d 'de' MMMM", Pt);

        string first = FirstDay.Month == LastDay.Month && FirstDay.Year == LastDay.Year ? FirstDay.ToString("%d", Pt) : FirstDay.ToString("d 'de' MMMM", Pt);
        return $"{first} a {LastDay.ToString("d 'de' MMMM", Pt)}";
    }

    private static DateTime Earlier(DateTime a, DateTime b) => a < b ? a : b;
}
