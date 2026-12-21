// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI.Statistics;

/// <summary>
/// "Estatisticas" tool page: the verdict of a period, one clickable card per component, what deserves attention and the
/// programs used. A card opens its detail in place (<see cref="StatisticsDetailView" />). Built on first use; the files are
/// read and analysed off the UI thread each time the page is shown or the period changes, never on a timer, and what was
/// read is let go when the page is hidden (another page, or the window in the tray).
/// </summary>
public sealed class StatisticsPanel : UserControl, IThemedControl
{
    private const int MaxPrograms = 8;

    private readonly TelemetryHistoryService _history;
    private readonly Func<IComputer> _computer;
    private readonly List<HistoryPeriod> _periods = new();
    private readonly ToolbarRow _toolbar;
    private readonly FluentButton _back;
    private readonly Label _title;
    private readonly SegmentedBar _period;
    private readonly FeedbackButton _copy;
    private readonly FluentButton _preview;
    private readonly ScrollHost _host;
    private readonly StackPanel _page;
    private readonly FluentSectionCard _stateCard;
    private readonly NoteLabel _stateNote;
    private readonly ToolbarRow _stateActions;
    private readonly HealthHeader _health = new();
    private readonly WrapGrid _grid;
    private readonly GroupHeader _problemsHeader = new() { Text = "O que merece atenção" };
    private readonly StackPanel _problems;
    private readonly BarListCard _programs;
    private readonly FluentSectionCard _dataCard;
    private HistoryPeriod _selected = HistoryPeriod.Days7;
    private HistoryAnalysis _analysis;
    private StatisticsDetailView _detail;
    private Control _detailSource;
    private int _loadVersion;

    public StatisticsPanel(TelemetryHistoryService history, Func<IComputer> computer)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Dock = DockStyle.Fill;
        _history = history;
        _computer = computer;

        _back = PageMetrics.FitButton(new FluentButton { Text = "Voltar", Visible = false });
        _back.Click += (_, _) => GoBack();
        _title = new Label { AutoSize = false, Height = FluentStyle.DisplayFont.Height, Font = FluentStyle.DisplayFont, AutoEllipsis = true, UseMnemonic = false, Tag = PageMetrics.Fill };
        _period = new SegmentedBar { Tag = PageMetrics.AlignRight, AccessibleName = "Período" };
        _period.SelectionChanged += (_, _) =>
        {
            _selected = _periods[_period.SelectedIndex];
            RefreshData();
        };
        _toolbar = new ToolbarRow { Dock = DockStyle.Top, Height = LogicalToDeviceUnits(44), Padding = new Padding(0, 0, 0, LogicalToDeviceUnits(12)) };
        _toolbar.Controls.AddRange(new Control[] { _back, _title, _period });

        _stateNote = new NoteLabel(string.Empty) { Dock = DockStyle.Top };
        FluentButton enable = PageMetrics.FitButton(new FluentButton { Text = "Ativar histórico", Variant = FluentButtonVariant.Accent });
        enable.Click += (_, _) =>
        {
            _history.Enabled = true;
            RefreshData();
        };
        _stateActions = new ToolbarRow { OnSurface = true, Dock = DockStyle.Top };
        _stateActions.Controls.Add(enable);
        _stateCard = new FluentSectionCard { AutoHeight = true, Visible = false };
        _stateCard.Controls.Add(_stateActions);
        _stateCard.Controls.Add(_stateNote);

        _grid = new WrapGrid { Dock = DockStyle.Top, MinColumnWidth = 300 };
        foreach (HistoryArea area in HistoryAreas.All)
        {
            StatisticsCard card = new(area);
            card.Click += (_, _) => OpenDetail(area, card);
            _grid.Controls.Add(card);
        }

        _problems = new StackPanel { Dock = DockStyle.Top, Gap = 8 };
        _programs = new BarListCard("Programas mais usados", "Tempo em primeiro plano, com a temperatura média da CPU e da GPU", "Sem programas registados neste período");

        _copy = PageMetrics.FitButton(new FeedbackButton { Text = "Copiar resumo para IA", Variant = FluentButtonVariant.Accent });
        _copy.Click += (_, _) => CopySummary();
        _preview = PageMetrics.FitButton(new FluentButton { Text = "Pré-visualizar..." });
        _preview.Click += (_, _) => AiExportPreviewDialog.ShowFor(_preview, _history, _computer(), _selected);
        ToolbarRow actions = new() { OnSurface = true, Dock = DockStyle.Top, Height = LogicalToDeviceUnits(44) };
        actions.Controls.Add(_copy);
        actions.Controls.Add(_preview);
        ToolbarRow folder = HistoryActions.FolderRow(_history.Directory, true, "Guardados em");
        folder.Dock = DockStyle.Top;
        _dataCard = new FluentSectionCard { Title = "Os seus dados", Subtitle = "Ficam só neste PC e só há registo com a aplicação aberta, também na bandeja", AutoHeight = true };
        _dataCard.Controls.Add(folder);
        _dataCard.Controls.Add(actions);

        _page = new StackPanel { Dock = DockStyle.Top };
        _page.Controls.AddRange(new Control[] { _stateCard, _health, _grid, _problemsHeader, _problems, _programs, _dataCard });
        _host = new ScrollHost(_page) { Dock = DockStyle.Fill };
        Controls.Add(_host);
        Controls.Add(_toolbar);
        SetContentVisible(false);
        ShowTitle();
        ApplyTheme(Theme.Current);
    }

    /// <summary>Reads the selected period again (page opened, period changed, history switched on).</summary>
    public void RefreshData()
    {
        FillPeriods();
        int version = ++_loadVersion;
        if (!_history.Enabled)
        {
            ShowState("Histórico desligado",
                "O registo está desligado nas Definições, por isso não há estatísticas. Ao ativá-lo, a aplicação guarda um resumo por minuto " +
                "enquanto estiver aberta. Nada é recolhido com ela fechada e nada sai deste PC.", true);
            return;
        }

        // The files are read on the thread pool; the result is handed back to the UI thread explicitly, whatever the caller's context.
        HistoryPeriod period = _selected;
        Task.Run(() => HistoryAnalysis.Load(_history, period, DateTime.UtcNow)).ContinueWith(task =>
        {
            try
            {
                if (!IsDisposed && IsHandleCreated)
                    BeginInvoke(new Action(() => ShowResult(version, task)));
            }
            catch (InvalidOperationException)
            {
                // The page was closed while the history was being read.
            }
        }, TaskScheduler.Default);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible)
            RefreshData();
        else
            ReleaseData();
    }

    /// <summary>
    /// Lets go of the minutes read (several MB for a month); they are read again when the page is shown. Windows Forms
    /// does not tell a page that its window was hidden, so the window calls this when it goes to the tray.
    /// </summary>
    public void ReleaseData()
    {
        _loadVersion++;
        _analysis = null;
        _detail?.ReleaseData();
    }

    public void ApplyTheme(Theme theme)
    {
        BackColor = theme.BackgroundColor;
        _toolbar.ApplyTheme(theme);
        _title.ForeColor = theme.ForegroundColor;
        _host.ApplyTheme(theme);
        _detail?.ApplyTheme(theme);
    }

    private void ShowResult(int version, Task<HistoryAnalysis> task)
    {
        if (version != _loadVersion || IsDisposed)
            return;

        if (task.IsFaulted)
            ShowState("Não foi possível ler o histórico", task.Exception?.GetBaseException().Message ?? string.Empty, false);
        else if (task.Result.IsEmpty)
            ShowState("Ainda sem dados neste período", "Escolha um período maior ou volte daqui a um minuto: o primeiro resumo fica pronto ao fim de " +
                                                      "um minuto com a aplicação aberta, mesmo minimizada na bandeja.", false);
        else
            Show(task.Result);
    }

    // The periods offered never go past the retention (older days are already deleted).
    private void FillPeriods()
    {
        List<HistoryPeriod> periods = new();
        foreach (HistoryPeriod p in Enum.GetValues<HistoryPeriod>())
        {
            if (HistoryAnalysis.PeriodDays(p) <= _history.RetentionDays)
                periods.Add(p);
        }

        if (periods.Count == _periods.Count)
            return;

        _periods.Clear();
        _periods.AddRange(periods);
        if (!_periods.Contains(_selected))
            _selected = _periods[^1];

        _period.SetItems(_periods.ConvertAll(ShortLabel).ToArray(), _periods.IndexOf(_selected));
        _toolbar.PerformLayout();
    }

    private static string ShortLabel(HistoryPeriod period) => period switch
    {
        HistoryPeriod.LastHour => "Última hora",
        HistoryPeriod.Today => "Hoje",
        _ => $"{HistoryAnalysis.PeriodDays(period)} dias"
    };

    private void ShowState(string title, string text, bool offerEnable)
    {
        CloseDetail();
        _analysis = null;
        _stateCard.Title = title;
        _stateNote.Text = text;
        _stateActions.Visible = offerEnable;
        SetContentVisible(false);
        _stateCard.Visible = true;
        _stateCard.PerformLayout();
        Relayout();
    }

    private void Show(HistoryAnalysis a)
    {
        _analysis = a;
        SuspendLayout();
        _stateCard.Visible = false;
        SetContentVisible(true);
        _health.SetData(a);
        foreach (Control card in _grid.Controls)
            ((StatisticsCard)card).SetData(a);

        ControlRows.Replace(_problems, a.Problems.ConvertAll<Control>(p =>
        {
            ProblemCard card = new(p, true);
            card.Click += (_, _) => OpenDetail(card.Area, card);
            return card;
        }));
        _problems.Visible = _problemsHeader.Visible = a.Problems.Count > 0;

        int count = Math.Min(MaxPrograms, a.Apps.Count);
        double longest = count > 0 ? a.Apps[0].Minutes : 1;
        _programs.SetItems(a.Apps.GetRange(0, count).ConvertAll(app => new BarItem(app.Name, app.Minutes / longest, ChartData.FormatMinutes(app.Minutes),
            $"CPU {ChartData.Format(HistoryChannel.CpuTemp, app.Avg(HistoryChannel.CpuTemp))}  ·  GPU {ChartData.Format(HistoryChannel.GpuTemp, app.Avg(HistoryChannel.GpuTemp))}")));
        ResumeLayout(true);
        Relayout();

        _detail?.SetAnalysis(a);
    }

    private void SetContentVisible(bool visible)
    {
        foreach (Control c in new Control[] { _health, _grid, _problemsHeader, _problems, _programs, _dataCard })
            c.Visible = visible;
    }

    // Rows added before the scrollbar appeared keep their old width until their list lays out again: the host decides
    // the scrollbar first, then the lists and the page follow the final width.
    private void Relayout()
    {
        for (int pass = 0; pass < 2; pass++)
        {
            _grid.PerformLayout();
            _problems.PerformLayout();
            _dataCard.PerformLayout();
            _page.PerformLayout();
            _host.PerformLayout();
        }
    }

    internal void OpenDetail(HistoryArea area, Control source)
    {
        if (_analysis == null)
            return;

        CloseDetail();
        _detailSource = source;
        _detail = new StatisticsDetailView(area, _analysis) { Dock = DockStyle.Fill };
        Controls.Add(_detail);
        _detail.BringToFront();
        _host.Visible = false;
        ShowTitle(HistoryAreas.Title(area));
        _back.Focus();
    }

    /// <summary>From a day to all the days, and from there to the cards.</summary>
    private void GoBack()
    {
        if (_detail is { IsDayOpen: true })
        {
            _detail.ShowDay(null);
            return;
        }

        CloseDetail();
        if (_detailSource is { IsDisposed: false, CanFocus: true })
            _detailSource.Focus();
    }

    private void CloseDetail()
    {
        if (_detail == null)
            return;

        Controls.Remove(_detail);
        _detail.Dispose();
        _detail = null;
        _host.Visible = true;
        ShowTitle();
    }

    private void ShowTitle(string area = null)
    {
        _title.Text = area ?? "Estatísticas";
        _back.Visible = area != null;
        _toolbar.PerformLayout();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_detail != null && keyData is Keys.Escape or (Keys.Alt | Keys.Left))
        {
            GoBack();
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    // One click: build the same Markdown as the preview and copy it, with the confirmation on the button itself.
    private async void CopySummary()
    {
        _copy.Enabled = false;
        try
        {
            string markdown = await HistoryActions.BuildMarkdownAsync(_history, _computer(), _selected);
            if (!_copy.IsDisposed)
                _copy.Flash(HistoryActions.TryCopy(markdown) ? HistoryActions.CopiedText : HistoryActions.BusyText);
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            if (!_copy.IsDisposed)
                _copy.Flash(HistoryActions.BusyText);
        }
        finally
        {
            if (!_copy.IsDisposed)
                _copy.Enabled = true;
        }
    }
}
