// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI.Statistics;

/// <summary>
/// "Estatisticas" tool page: what the telemetry history recorded over a period. Built on first use; the files are read
/// and analysed off the UI thread each time the page is opened or the period changes, never on a timer.
/// </summary>
public sealed partial class StatisticsPanel : UserControl, IThemedControl
{
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-PT");

    private readonly TelemetryHistoryService _history;
    private readonly Func<IComputer> _computer;
    private readonly List<HistoryPeriod> _periods = new();
    private readonly StackPanel _page;
    private readonly ScrollHost _host;
    private readonly FluentComboBox _period;
    private readonly Label _coverage;
    private readonly FluentButton _export;
    private readonly FeedbackButton _copy;
    private readonly FluentSectionCard _stateCard;
    private readonly NoteLabel _stateNote;
    private readonly ToolbarRow _stateActions;
    private readonly WrapGrid _grid;
    private readonly StatisticsCard _cpuCard;
    private readonly StatisticsCard _gpuCard;
    private readonly StatisticsCard _memoryCard;
    private readonly StatisticsCard _systemCard;
    private readonly Label _footnote;
    private int _loadVersion;
    private bool _filling;

    public StatisticsPanel(TelemetryHistoryService history, Func<IComputer> computer)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Dock = DockStyle.Fill;
        _history = history;
        _computer = computer;

        _period = new FluentComboBox { Width = LogicalToDeviceUnits(170) };
        _period.SelectedIndexChanged += (_, _) =>
        {
            if (!_filling)
                RefreshData();
        };
        _coverage = new Label { AutoSize = false, Height = FluentStyle.UiFont.Height + 4, Font = FluentStyle.UiFont, AutoEllipsis = true, Tag = PageMetrics.Fill };
        _copy = PageMetrics.FitButton(new FeedbackButton { Text = "Copiar resumo para IA", Variant = FluentButtonVariant.Accent, Tag = PageMetrics.AlignRight });
        _copy.Click += (_, _) => CopySummary();
        _export = PageMetrics.FitButton(new FluentButton { Text = "Pré-visualizar...", Tag = PageMetrics.AlignRight });
        _export.Click += (_, _) => AiExportPreviewDialog.ShowFor(_export, _history, _computer(), SelectedPeriod);
        ToolbarRow toolbar = new();
        toolbar.Controls.Add(_period);
        toolbar.Controls.Add(_coverage);
        toolbar.Controls.Add(_export);
        toolbar.Controls.Add(_copy);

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

        _cpuCard = new StatisticsCard("CPU", HistoryChannel.CpuTemp, HistoryChannel.CpuTemp, HistoryChannel.CpuLoad, HistoryChannel.CpuPower, HistoryChannel.CpuClock);
        _gpuCard = new StatisticsCard("GPU", HistoryChannel.GpuTemp, HistoryChannel.GpuTemp, HistoryChannel.GpuHotSpot, HistoryChannel.GpuLoad, HistoryChannel.GpuPower, HistoryChannel.VramUsedMb);
        _memoryCard = new StatisticsCard("Memória e Commit", HistoryChannel.CommitPercent, HistoryChannel.RamPercent, HistoryChannel.CommitPercent);
        _systemCard = new StatisticsCard("Sistema", HistoryChannel.DiskTemp, HistoryChannel.DiskTemp, HistoryChannel.DiskActivity, HistoryChannel.FanMinRpm, HistoryChannel.FanAvgRpm, HistoryChannel.Fps, HistoryChannel.OnePercentLow);
        _grid = new WrapGrid { Dock = DockStyle.Top, MinColumnWidth = 380 };
        _grid.Controls.AddRange(new Control[] { _cpuCard, _gpuCard, _memoryCard, _systemCard });

        _footnote = new Label
        {
            AutoSize = false,
            Height = FluentStyle.UiFontSmall.Height + 4,
            Font = FluentStyle.UiFontSmall,
            AutoEllipsis = true,
            Text = "Só há dados dos períodos em que a aplicação esteve aberta (também na bandeja). Horas locais deste PC."
        };

        _page = new StackPanel { Dock = DockStyle.Top };
        _page.Controls.Add(toolbar);
        _page.Controls.Add(_stateCard);
        _page.Controls.Add(_grid);
        BuildLists();
        _page.Controls.Add(_footnote);
        _page.Controls.Add(HistoryActions.FolderRow(_history.Directory, false, "Ficheiros guardados em"));
        _host = new ScrollHost(_page) { Dock = DockStyle.Fill };
        Controls.Add(_host);

        ApplyTheme(Theme.Current);
    }

    private HistoryPeriod SelectedPeriod => _period.SelectedIndex >= 0 && _period.SelectedIndex < _periods.Count ? _periods[_period.SelectedIndex] : HistoryPeriod.Today;

    /// <summary>Reads the selected period again (page opened, period changed, history switched on).</summary>
    public void RefreshData()
    {
        FillPeriods();
        int version = ++_loadVersion;
        if (!_history.Enabled)
        {
            ShowState("Histórico desligado",
                "O registo de telemetria está desligado nas Definições, por isso não há estatísticas. Ao ativá-lo, a aplicação guarda um " +
                "resumo por minuto enquanto estiver aberta; nada é recolhido com ela fechada.", true);
            return;
        }

        HistoryPeriod period = SelectedPeriod;
        _coverage.Text = "A ler o histórico...";
        SetExportEnabled(false);

        // The files are read on the thread pool; the result is handed back to the UI thread explicitly, whatever the caller's context.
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

    private void ShowResult(int version, Task<HistoryAnalysis> task)
    {
        if (version != _loadVersion || IsDisposed)
            return;

        if (task.IsFaulted)
        {
            Exception error = task.Exception?.GetBaseException();
            ShowState("Não foi possível ler o histórico", error?.Message ?? string.Empty, false);
            return;
        }

        HistoryAnalysis analysis = task.Result;
        if (analysis.IsEmpty)
        {
            ShowState("Ainda sem dados neste período",
                "O primeiro resumo fica disponível ao fim de um minuto com a aplicação aberta. Só são recolhidos dados enquanto a " +
                "aplicação está aberta, também quando está minimizada na bandeja.", false);
            return;
        }

        Apply(analysis);
    }

    public void ApplyTheme(Theme theme)
    {
        BackColor = theme.BackgroundColor;
        _host.ApplyTheme(theme);
        _coverage.ForeColor = theme.ForegroundColor;
        _coverage.BackColor = theme.BackgroundColor;
        _footnote.ForeColor = theme.MutedForegroundColor;
        _footnote.BackColor = theme.BackgroundColor;
    }

    // The periods offered never go past the retention (older days are already deleted).
    private void FillPeriods()
    {
        HistoryPeriod selected = _periods.Count > 0 ? SelectedPeriod : HistoryPeriod.Today;
        _filling = true;
        _periods.Clear();
        _period.Items.Clear();
        foreach (HistoryPeriod p in Enum.GetValues<HistoryPeriod>())
        {
            if (HistoryAnalysis.PeriodDays(p) > _history.RetentionDays)
                continue;

            _periods.Add(p);
            _period.Items.Add(HistoryAnalysis.PeriodLabel(p));
        }

        _period.SelectedIndex = Math.Max(0, _periods.IndexOf(selected));
        _filling = false;
    }

    private void ShowState(string title, string text, bool offerEnable)
    {
        SuspendLayout();
        _stateCard.Title = title;
        _stateNote.Text = text;
        _stateActions.Visible = offerEnable;
        _stateCard.Visible = true;
        _grid.Visible = false;
        SetListsVisible(false);
        _coverage.Text = offerEnable ? "Histórico desligado" : "Sem dados";
        SetExportEnabled(!offerEnable);
        ResumeLayout(true);
        _stateCard.PerformLayout();
        RelayoutPage();
    }

    private void Apply(HistoryAnalysis a)
    {
        SuspendLayout();
        _stateCard.Visible = false;
        _grid.Visible = true;
        SetExportEnabled(true);
        _coverage.Text = string.Format(Pt, "Cobertura {0:F0}% · {1:N0} de {2:N0} min registados · {3} {4}",
            a.Coverage * 100, a.RecordedMinutes, a.PeriodMinutes, a.Gaps, a.Gaps == 1 ? "interrupção" : "interrupções");

        _cpuCard.SetData(a, $"Acima de {HistoryChannels.CpuTempThreshold:F0} °C: {Minutes(a.CpuAboveSeconds)}");
        _gpuCard.SetData(a, $"Acima de {HistoryChannels.GpuTempThreshold:F0} °C: {Minutes(a.GpuAboveSeconds)} · Hot Spot acima de {HistoryChannels.GpuHotSpotThreshold:F0} °C: {Minutes(a.HotSpotAboveSeconds)}");
        _memoryCard.SetData(a, "Commit = RAM + paginação; alerta acima de 90 %");
        _systemCard.SetData(a, "FPS só enquanto o HUD mede um jogo");
        ApplyLists(a);

        ResumeLayout(true);
        _grid.PerformLayout();
        RelayoutPage();
    }

    // Rows added before the scrollbar appeared keep their old width until their list lays out again: the host decides
    // the scrollbar first, then the lists and the page follow the final width.
    private void RelayoutPage()
    {
        _page.PerformLayout();
        _host.PerformLayout();
        RelayoutLists();
        _page.PerformLayout();
        _host.PerformLayout();
    }
    private void SetExportEnabled(bool enabled) => _export.Enabled = _copy.Enabled = enabled;

    // One click: build the same Markdown as the preview and copy it, with the confirmation on the button itself.
    private async void CopySummary()
    {
        _copy.Enabled = false;
        try
        {
            string markdown = await HistoryActions.BuildMarkdownAsync(_history, _computer(), SelectedPeriod);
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

    internal static string Minutes(long seconds) => seconds < 60 ? $"{seconds} s" : string.Format(Pt, "{0:N0} min", seconds / 60);
}
