// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Globalization;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Statistics;
using LibreHardwareMonitor.Windows.Forms.Utilities;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI.Settings;

/// <summary>"Historico e Diagnostico" card: the telemetry history switch, its retention, privacy and disk use.</summary>
public sealed partial class SettingsPanel
{
    private const string HistoryExplanation =
        "Enquanto a aplicação está aberta (também na bandeja), guarda um resumo por minuto (mínimo, média e máximo) da CPU, GPU, " +
        "memória, disco, ventoinhas e FPS. Escreve em lotes de 5 em 5 minutos para poupar o SSD organiza os ficheiros por mês, comprime " +
        "os dias anteriores e apaga sozinho o que passar do prazo escolhido. Dos processos guarda apenas o nome do executável (a app em primeiro plano e, em picos anómalos, os que mais " +
        "consumiam), nunca títulos de janelas, separadores ou linhas de comando. Com a aplicação fechada não se regista nada, e os " +
        "dados nunca saem deste PC.";

    private static readonly CultureInfo Portuguese = CultureInfo.GetCultureInfo("pt-PT");

    private SettingRow _historySizeRow;

    private Control BuildHistoryCard()
    {
        TelemetryHistoryService history = _context.History;
        FluentSectionCard card = new()
        {
            Title = "Histórico e diagnóstico",
            Subtitle = "Caixa negra local para perceber picos, aquecimento e consumo em idle.",
            AutoHeight = true
        };

        SettingRow enabled = new("Registar histórico de telemetria", "Resumos de 1 em 1 minuto enquanto a aplicação está aberta",
            Toggle(() => history.Enabled, v =>
            {
                history.Enabled = v;
                SyncState();
            }), false) { ShowDivider = false };

        FluentComboBox retention = new();
        foreach (int days in TelemetryHistoryService.RetentionChoices)
            retention.Items.Add($"{days} dias");
        retention.SelectedIndexChanged += (_, _) =>
        {
            if (_syncing || retention.SelectedIndex < 0)
                return;

            history.RetentionDays = TelemetryHistoryService.RetentionChoices[retention.SelectedIndex];
            UpdateHistorySize();
        };
        _sync.Add(() => retention.SelectedIndex = Math.Max(0, Array.IndexOf(TelemetryHistoryService.RetentionChoices, history.RetentionDays)));

        ToolbarRow namesToggle = Toggle(() => history.IncludeProcessNames, v => history.IncludeProcessNames = v);
        SettingRow names = new("Incluir nomes de processos em picos", "Só o nome do executável; desligado, nenhum nome é guardado", namesToggle, false);
        _sync.Add(() =>
        {
            namesToggle.Enabled = history.Enabled;
            names.Invalidate();
        });

        SettingRow folder = new("Pasta dos dados", AppInfo.IsPortable ? "Junto da aplicação (modo portátil)" : "Uma subpasta por mês, dias anteriores comprimidos",
            HistoryActions.FolderRow(history.Directory, true), false);

        _historySizeRow = new SettingRow("Espaço ocupado", string.Empty, null);
        _sync.Add(UpdateHistorySize);

        FluentButton clear = PageMetrics.FitButton(new FluentButton { Text = "Apagar histórico", Variant = FluentButtonVariant.Danger });
        clear.Click += (_, _) =>
        {
            if (!FluentConfirmDialog.Ask(FindForm(), "Apagar histórico",
                    "Apagar todo o histórico de telemetria e os incidentes registados? Esta ação não pode ser desfeita.", "Apagar", destructive: true))
                return;

            history.DeleteAll();
            UpdateHistorySize();
        };
        ToolbarRow clearRow = new() { OnSurface = true, Height = LogicalToDeviceUnits(32) };
        clearRow.Controls.Add(clear);

        FeedbackButton copy = PageMetrics.FitButton(new FeedbackButton { Text = "Copiar resumo" });
        copy.Click += async (_, _) =>
        {
            copy.Enabled = false;
            try
            {
                string markdown = await HistoryActions.BuildMarkdownAsync(history, _context.Computer, HistoryPeriod.Days7);
                copy.Flash(HistoryActions.TryCopy(markdown) ? HistoryActions.CopiedText : HistoryActions.BusyText);
            }
            finally
            {
                copy.Enabled = true;
            }
        };
        FluentButton export = PageMetrics.FitButton(new FluentButton { Text = "Pré-visualizar..." });
        export.Click += (_, _) => AiExportPreviewDialog.ShowFor(export, history, _context.Computer, HistoryPeriod.Days7);
        ToolbarRow exportRow = new() { OnSurface = true, Height = LogicalToDeviceUnits(32) };
        exportRow.Controls.Add(copy);
        exportRow.Controls.Add(export);

        return Stack(card,
            enabled,
            new SettingRow("Retenção do histórico", "O que for mais antigo é apagado automaticamente", retention, false),
            names,
            folder,
            _historySizeRow,
            new SettingRow("Diagnóstico para IA", "Últimos 7 dias em Markdown, para colar numa IA", exportRow, false),
            new SettingRow("Limpar", "Remove os ficheiros e o que está em memória", clearRow, false),
            new NoteLabel(HistoryExplanation));
    }

    // Real size on disk, and an honest estimate for the chosen retention (8 to 24 hours a day with the application open).
    private void UpdateHistorySize()
    {
        if (_historySizeRow == null)
            return;

        TelemetryHistoryService history = _context.History;
        int days = history.RetentionDays;
        double low = days * TelemetryHistoryService.EstimateBytesPerDay(8) / (1024.0 * 1024.0);
        double high = days * TelemetryHistoryService.EstimateBytesPerDay(24) / (1024.0 * 1024.0);
        _historySizeRow.Description = string.Format(Portuguese, "Estimativa para {0} dias: ~{1:F1} a {2:F1} MB (8 a 24 h por dia)", days, low, high);
        _historySizeRow.SetValue(FormatBytes(history.SizeOnDisk()), history.Enabled ? "a registar" : "desligado");
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024 * 1024)
            return string.Format(Portuguese, "{0:F0} KB", bytes / 1024.0);

        return string.Format(Portuguese, "{0:F1} MB", bytes / (1024.0 * 1024.0));
    }
}
