// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI.Statistics;

/// <summary>
/// Detail of one area: a large chart per metric, its figures, where the time went, which programs weighed the most and
/// every occurrence. Clicking a day of the chart narrows the whole page to that day.
/// </summary>
public sealed class StatisticsDetailView : UserControl, IThemedControl
{
    private const int MaxOccurrences = 15;
    private const int MaxPrograms = 6;
    private const int MinProgramMinutes = 5;
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-PT");

    private readonly HistoryArea _area;
    private readonly HistoryChannel[] _channels;
    private readonly StackPanel _page;
    private readonly ScrollHost _host;
    private readonly SegmentedBar _metrics;
    private readonly FluentButton _allDays;
    private readonly FluentSectionCard _chartCard;
    private readonly HistoryChart _chart;
    private readonly StatTile _average = new("Média");
    private readonly StatTile _usual = new("Habitual (80 % do tempo)");
    private readonly StatTile _maximum = new("Máximo");
    private readonly StatTile _above = new("Tempo na zona de atenção");
    private readonly WrapGrid _tiles;
    private readonly BarListCard _distribution;
    private readonly BarListCard _programs;
    private readonly WrapGrid _lists;
    private readonly StackPanel _problems;
    private readonly FluentSectionCard _occurrencesCard;
    private readonly StackPanel _occurrences;
    private HistoryAnalysis _period;
    private HistoryAnalysis _shown;
    private DateTime? _day;

    public StatisticsDetailView(HistoryArea area, HistoryAnalysis analysis)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        _area = area;
        _channels = HistoryAreas.Channels(area);

        _metrics = new SegmentedBar();
        _metrics.SetItems(Array.ConvertAll(_channels, HistoryAreas.ShortName), 0);
        _metrics.SelectionChanged += (_, _) => ShowChannel();
        _allDays = PageMetrics.FitButton(new FluentButton { Text = "Ver todos os dias", Visible = false, Tag = PageMetrics.AlignRight });
        _allDays.Click += (_, _) => ShowDay(null);
        ToolbarRow toolbar = new();
        toolbar.Controls.Add(_metrics);
        toolbar.Controls.Add(_allDays);

        _chart = new HistoryChart { Dock = DockStyle.Top };
        _chart.DayClicked += day => ShowDay(day);
        _chartCard = new FluentSectionCard { AutoHeight = true };
        _chartCard.Controls.Add(_chart);

        _tiles = new WrapGrid { Dock = DockStyle.Top, MinColumnWidth = 220 };
        _tiles.Controls.AddRange(new Control[] { _average, _usual, _maximum, _above });

        _distribution = new BarListCard("Onde passou o tempo", "Minutos em cada intervalo de valores", "Sem leituras neste período");
        _programs = new BarListCard("Com que programas", "Valor médio com cada programa em primeiro plano", "Sem programas registados neste período");
        _lists = new WrapGrid { Dock = DockStyle.Top, MinColumnWidth = 360 };
        _lists.Controls.AddRange(new Control[] { _distribution, _programs });

        _problems = new StackPanel { Dock = DockStyle.Top };
        _occurrences = new StackPanel { Dock = DockStyle.Top, OnSurface = true, Gap = 0 };
        _occurrencesCard = new FluentSectionCard { Title = "Ocorrências", AutoHeight = true };
        _occurrencesCard.Controls.Add(_occurrences);

        _page = new StackPanel { Dock = DockStyle.Top };
        _page.Controls.AddRange(new Control[] { toolbar, _chartCard, _tiles, _problems, _lists, _occurrencesCard });
        _host = new ScrollHost(_page) { Dock = DockStyle.Fill };
        Controls.Add(_host);
        SetAnalysis(analysis);
        ApplyTheme(Theme.Current);
    }

    /// <summary>Shows another period (or the same one read again); a chosen day only makes sense in the period it came from.</summary>
    public void SetAnalysis(HistoryAnalysis analysis)
    {
        // Null after ReleaseData: the same page is being shown again, so the chosen day stays.
        DateTime? day = _period == null ? _day : null;
        _period = analysis;
        ShowDay(day);
    }

    /// <summary>Lets go of the minutes while the page is hidden; what is drawn stays until <see cref="SetAnalysis" />.</summary>
    public void ReleaseData()
    {
        _period = null;
        _shown = null;
    }

    /// <summary>True when Back should first return to all the days.</summary>
    public bool IsDayOpen => _day != null;

    public void ShowDay(DateTime? day)
    {
        if (_period == null)
            return;

        _day = day;
        _shown = day is { } d ? _period.ForDay(d) : _period;
        _allDays.Visible = day != null;
        FillProblems();
        ShowChannel();
        _allDays.Parent?.PerformLayout();
    }

    public void ApplyTheme(Theme theme)
    {
        BackColor = theme.BackgroundColor;
        _host.ApplyTheme(theme);
    }

    internal void SelectMetric(int index)
    {
        _metrics.SelectedIndex = index;
        ShowChannel();
    }

    private void ShowChannel()
    {
        if (_shown == null)
            return;

        HistoryChannel channel = _channels[Math.Max(0, _metrics.SelectedIndex)];
        ChannelProfile p = HistoryStatistics.Profile(_shown.Buckets, channel);
        string scope = _day is { } day ? day.ToString("dddd, d 'de' MMMM", Pt) : HistoryAnalysis.PeriodLabel(_shown.Period).ToLowerFirst();
        _chartCard.Title = $"{HistoryAreas.ShortName(channel)}  ·  {scope}";
        _chartCard.Subtitle = HistoryAreas.Explain(channel);
        _chart.SetData(ChartData.Create(_shown, channel));

        bool data = p.Minutes > 0;
        _average.SetValue(ChartData.Format(channel, p.Summary.Avg), data ? $"em {ChartData.FormatMinutes(p.Minutes)} registados" : "sem leituras");
        _usual.SetValue(data ? ChartData.FormatRange(channel, p.Low, p.High) : "-", data ? $"mínimo de {ChartData.Format(channel, p.Summary.Min)}" : string.Empty);
        _maximum.SetValue(ChartData.Format(channel, p.Summary.Max),
            data ? HistoryProblem.FormatWhen(p.MaxUtc) + (p.MaxForeground != null ? $", com {AppUsage.DisplayName(p.MaxForeground)}" : string.Empty) : string.Empty);
        float limit = ChartData.LimitOf(channel);
        _above.Visible = !float.IsNaN(limit);
        if (_above.Visible)
        {
            long seconds = SecondsAbove(channel, limit);
            _above.SetValue(seconds == 0 ? "Nenhum" : TelemetryRule.FormatDuration(seconds), $"a partir de {ChartData.Format(channel, limit)}");
        }

        FillDistribution(channel, p.Minutes);
        FillPrograms(channel);
        Relayout();
    }

    // Temperatures have their real seconds in every minute; the rest is counted in whole minutes.
    private long SecondsAbove(HistoryChannel channel, float limit) => channel switch
    {
        HistoryChannel.CpuTemp => _shown.CpuAboveSeconds,
        HistoryChannel.GpuTemp => _shown.GpuAboveSeconds,
        HistoryChannel.GpuHotSpot => _shown.HotSpotAboveSeconds,
        _ => _shown.Buckets.FindAll(b => b.Avg(channel) >= limit).Count * 60L
    };

    private void FillDistribution(HistoryChannel channel, int total)
    {
        List<ValueBand> bands = HistoryStatistics.Distribution(_shown, channel);
        int longest = 1;
        foreach (ValueBand b in bands)
            longest = Math.Max(longest, b.Minutes);

        _distribution.SetItems(bands.ConvertAll(b => new BarItem(ChartData.FormatRange(channel, b.From, b.To),
            b.Minutes / (double)longest, $"{100.0 * b.Minutes / Math.Max(1, total):F0} %", ChartData.FormatMinutes(b.Minutes))));
    }

    private void FillPrograms(HistoryChannel channel)
    {
        List<AppUsage> apps = _shown.Apps.FindAll(a => a.MinutesOf(channel) >= MinProgramMinutes);
        apps.Sort((a, b) => b.Avg(channel).CompareTo(a.Avg(channel)));
        if (apps.Count > MaxPrograms)
            apps.RemoveRange(MaxPrograms, apps.Count - MaxPrograms);

        float highest = apps.Count > 0 ? Math.Max(0.001f, apps[0].Avg(channel)) : 1;
        _programs.SetItems(apps.ConvertAll(a => new BarItem(a.Name, a.Avg(channel) / highest, ChartData.Format(channel, a.Avg(channel)), "em " + ChartData.FormatMinutes(a.MinutesOf(channel)))));
    }

    private void FillProblems()
    {
        List<HistoryProblem> problems = AreaSummary.ProblemsOf(_shown, _area);
        ControlRows.Replace(_problems, problems.ConvertAll<Control>(p => new ProblemCard(p, false)));
        _problems.Visible = problems.Count > 0;

        List<HistoryIncident> incidents = new();
        foreach (HistoryProblem p in problems)
            incidents.AddRange(p.Incidents);
        incidents.Sort((a, b) => b.StartUtc.CompareTo(a.StartUtc));

        List<Control> rows = new();
        for (int i = 0; i < incidents.Count && i < MaxOccurrences; i++)
            rows.Add(new IncidentRow(incidents[i], problems.Count > 1, i > 0));
        _occurrencesCard.Subtitle = incidents.Count > MaxOccurrences ? $"As {MaxOccurrences} mais recentes de {incidents.Count}, com os programas que mais pesavam" : "Mais recentes primeiro, com os programas que mais pesavam";
        _occurrencesCard.Visible = rows.Count > 0;
        ControlRows.Replace(_occurrences, rows);
    }

    // Rows added before the scrollbar appeared keep their old width until their list lays out again.
    private void Relayout()
    {
        for (int pass = 0; pass < 2; pass++)
        {
            _problems.PerformLayout();
            _occurrences.PerformLayout();
            _chartCard.PerformLayout();
            _occurrencesCard.PerformLayout();
            _tiles.PerformLayout();
            _lists.PerformLayout();
            _page.PerformLayout();
            _host.PerformLayout();
        }
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible)
            Relayout();
    }
}

internal static class ControlRows
{
    /// <summary>Swaps the children of a list, disposing the old ones.</summary>
    public static void Replace(StackPanel list, List<Control> rows)
    {
        list.SuspendLayout();
        while (list.Controls.Count > 0)
        {
            Control old = list.Controls[0];
            list.Controls.RemoveAt(0);
            old.Dispose();
        }

        foreach (Control row in rows)
            Theme.Current.Apply(row);

        list.Controls.AddRange(rows.ToArray());
        list.ResumeLayout(true);
    }
}
