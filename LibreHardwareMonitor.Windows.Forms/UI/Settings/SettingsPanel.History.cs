// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Statistics;
using LibreHardwareMonitor.Windows.Forms.Utilities;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI.Settings;

/// <summary>"Historico" and "Dados guardados" cards: what is recorded and, apart, where it is, how long it stays and how to use or delete it.</summary>
public sealed partial class SettingsPanel
{
    private static readonly string HistoryExplanation =
        L("Enquanto a aplicação está aberta (também na bandeja), guarda um resumo por minuto (mínimo, média e máximo) da CPU, GPU, " +
        "memória, disco, ventoinhas e FPS. Escreve em lotes de 5 em 5 minutos para poupar o SSD, organiza os ficheiros por mês, comprime " +
        "os dias anteriores e só apaga dados antigos se escolher um prazo. Dos processos guarda apenas o nome do executável (a app em primeiro plano e, em picos anómalos, os que mais " +
        "consumiam), nunca títulos de janelas, separadores ou linhas de comando. Com a aplicação fechada não se regista nada, e os " +
        "dados nunca saem deste PC.");

    private static readonly string KnowItIsFinal = L("Compreendo que estes dados não podem ser recuperados");

    private SettingRow _historySizeRow;

    private Control BuildHistoryCard()
    {
        TelemetryHistoryService history = _context.History;
        SettingRow enabled = new(L("Registar histórico de telemetria"), L("Resumos de 1 em 1 minuto enquanto a aplicação está aberta"),
            Toggle(() => history.Enabled, v =>
            {
                history.Enabled = v;
                SyncState();
            })) { Keywords = L("gravar estatísticas gráficos") };

        ToolbarRow namesToggle = Toggle(() => history.IncludeProcessNames, v => history.IncludeProcessNames = v);
        SettingRow names = new(L("Incluir nomes de processos em picos"), L("Só o nome do executável; desligado, nenhum nome é guardado"), namesToggle) { Keywords = L("privacidade programas aplicações") };
        ToolbarRow gamesToggle = Toggle(() => history.MeasureGames, v => history.MeasureGames = v);
        SettingRow games = new(L("Medir FPS nos jogos"), L("Em ecrã inteiro, mesmo sem o HUD"), gamesToggle) { Keywords = L("fotogramas desempenho overlay") };
        _sync.Add(() =>
        {
            namesToggle.Enabled = gamesToggle.Enabled = history.Enabled;
            names.Invalidate();
            games.Invalidate();
        });

        return Stack(Card(L("Histórico"), L("Caixa negra local para perceber picos, aquecimento e consumo em idle.")), enabled, games, names, new NoteLabel(HistoryExplanation));
    }

    private Control BuildDataCard()
    {
        TelemetryHistoryService history = _context.History;
        FluentComboBox retention = new();
        foreach (int months in TelemetryHistoryService.RetentionChoices)
            retention.Items.Add(months == TelemetryHistoryService.KeepForever ? L("Nunca apagar") : L($"Após {HistoryStorageText.Months(months)}"));
        retention.SelectedIndexChanged += (_, _) =>
        {
            if (_syncing || retention.SelectedIndex < 0)
                return;

            ChooseRetention(retention, TelemetryHistoryService.RetentionChoices[retention.SelectedIndex]);
        };
        _sync.Add(() => retention.SelectedIndex = Math.Max(0, Array.IndexOf(TelemetryHistoryService.RetentionChoices, history.RetentionMonths)));

        SettingRow folder = new(L("Pasta dos dados"), AppInfo.IsPortable ? L("Junto da aplicação (modo portátil)") : L("Uma subpasta por mês, dias anteriores comprimidos"),
            HistoryActions.FolderRow(history.Directory, true)) { Keywords = L("abrir localização") };

        _historySizeRow = new SettingRow(L("Espaço ocupado"), string.Empty, null) { Keywords = L("tamanho disco mb") };
        _sync.Add(UpdateHistorySize);

        FluentButton clear = PageMetrics.FitButton(new FluentButton { Text = L("Apagar histórico"), Variant = FluentButtonVariant.Danger });
        clear.Click += (_, _) =>
        {
            int days = history.RecordedDays().Count;
            if (!FluentConfirmDialog.Ask(FindForm(), L("Apagar todo o histórico?"),
                    L($"Vai apagar deste PC {Days(days)} de histórico ({HistoryStorageText.Size(history.SizeOnDisk())}):\n\n" +
                    $"  -  os resumos por minuto de temperaturas, cargas, ventoinhas e FPS;\n" +
                    $"  -  os alertas e picos registados, com os nomes dos programas;\n" +
                    $"  -  tudo o que a página Estatísticas mostra até agora.\n\n" +
                    $"As definições, os perfis das ventoinhas e o Overlay não mudam. O registo continua ligado e recomeça do zero."),
                    L("Apagar tudo"), destructive: true, KnowItIsFinal))
                return;

            history.DeleteAll();
            UpdateHistorySize();
        };

        FeedbackButton copy = PageMetrics.FitButton(new FeedbackButton { Text = L("Copiar resumo") });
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
        FluentButton export = PageMetrics.FitButton(new FluentButton { Text = L("Pré-visualizar...") });
        export.Click += (_, _) => AiExportPreviewDialog.ShowFor(export, history, _context.Computer, HistoryPeriod.Days7);

        return Stack(Card(L("Dados guardados"), L("Onde está o histórico, quanto ocupa e como o usar ou apagar.")),
            _historySizeRow,
            folder,
            new SettingRow(L("Apagar dados antigos"), L("Por omissão o histórico é guardado para sempre"), retention) { Keywords = L("prazo retenção limpar automático") },
            new SettingRow(L("Diagnóstico para IA"), L("Últimos 7 dias em Markdown, para colar numa IA"), Row(copy, export)) { Keywords = L("copiar resumo exportar relatório chatgpt claude") },
            new SettingRow(L("Apagar tudo"), L("Apaga todos os dias guardados; pede confirmação"), Row(clear)) { Keywords = L("limpar eliminar histórico") });
    }

    private static string Days(int count) => count == 1 ? L("1 dia") : L($"{count} dias");

    // Deleting cannot be undone, so a limit that already has older days asks first.
    private void ChooseRetention(FluentComboBox retention, int months)
    {
        TelemetryHistoryService history = _context.History;
        int lost = history.DaysOlderThan(months);
        if (lost > 0 && !FluentConfirmDialog.Ask(FindForm(), L("Apagar os dados antigos?"),
                L($"Ao escolher este prazo, {Days(lost)} com mais de {HistoryStorageText.Months(months)} {(lost == 1 ? L("é apagado") : L("são apagados"))} agora.\n\n" +
                $"Daqui em diante, cada dia é apagado sozinho quando passar de {HistoryStorageText.Months(months)}. Pode voltar a \"Nunca apagar\" quando quiser, mas o que já foi apagado não volta."),
                L("Apagar dados antigos"), destructive: true, KnowItIsFinal))
        {
            _syncing = true;
            retention.SelectedIndex = Array.IndexOf(TelemetryHistoryService.RetentionChoices, history.RetentionMonths);
            _syncing = false;
            return;
        }

        history.RetentionMonths = months;
        UpdateHistorySize();
    }

    // Real size on disk and the most it can reach with the chosen retention.
    private void UpdateHistorySize()
    {
        if (_historySizeRow == null)
            return;

        TelemetryHistoryService history = _context.History;
        _historySizeRow.Description = HistoryStorageText.Limit(history.RetentionMonths);
        _historySizeRow.SetValue(HistoryStorageText.Size(history.SizeOnDisk()), history.Enabled ? L("a registar") : L("desligado"));
    }
}
