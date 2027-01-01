// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System.Linq;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Statistics;
using LibreHardwareMonitor.Windows.Forms.Utilities;

namespace LibreHardwareMonitor.Windows.Forms.UI.Settings;

/// <summary>"Leitura dos sensores" and "Registo em CSV" cards: what is read, how often, and the log for a spreadsheet.</summary>
public sealed partial class SettingsPanel
{
    private Control BuildReadingCard()
    {
        FluentButton components = PageMetrics.FitButton(new FluentButton { Text = L("Escolher componentes") });
        OptionsMenu menu = new(components);
        SettingRow componentsRow = new(L("Componentes lidos"), L("Os restantes não aparecem"), Row(components)) { Keywords = string.Join(' ', _context.Components.Select(c => c.Text)) };
        foreach ((string text, UserOption option) in _context.Components)
        {
            menu.AddSwitch(text, option);
            option.Changed += (_, _) => componentsRow.SetValue(L($"{_context.Components.Count(c => c.Option.Value)} de {_context.Components.Count}"));
        }

        return Stack(Card(L("Leitura dos sensores"), L("O que é lido e com que frequência. Menos leituras gastam menos recursos.")),
            new SettingRow(L("Intervalo de leitura"), L("Enquanto a janela está aberta"), Choice(_context.UpdateInterval)) { Keywords = L("frequência velocidade segundos atualizar") },
            componentsRow,
            new SettingRow(L("Valores SMART dos discos"), L("Mudam devagar; pode ler menos vezes"), Choice(_context.SmartCycle)) { Keywords = L("ssd nvme saúde temperatura") },
            new SettingRow(L("Acordar discos em repouso"), L("Lê sempre, mas o disco não descansa"), Toggle(_context.WakeDrives)) { Keywords = L("hdd suspender dormir") },
            new SettingRow(L("Ignorar discos USB"), L("Aplica-se quando reabrir a aplicação"), Toggle(_context.IgnoreUsbDrives)) { Keywords = L("pen externo") });
    }

    private Control BuildLogCard() => Stack(Card(L("Registo em CSV"), L("Grava todos os sensores num ficheiro para abrir no Excel.")),
        new SettingRow(L("Registar sensores em CSV"), L("Só enquanto a aplicação está aberta"), Toggle(_context.LogSensors)) { Keywords = L("gravar exportar excel log") },
        new SettingRow(L("Intervalo do registo"), L("De quanto em quanto tempo grava uma linha"), Choice(_context.LogInterval)) { Keywords = L("frequência segundos log") },
        new SettingRow(L("Ficheiros do registo"), L("Quando começa um ficheiro novo"), Choice(_context.LogRotation)) { Keywords = L("dividir log") },
        new SettingRow(L("Pasta dos ficheiros"), L("Onde os registos são gravados"), HistoryActions.FolderRow(AppInfo.DataDirectory, true)) { Keywords = L("abrir localização log") });

    private ToolbarRow Toggle(UserOption option) => Toggle(() => option.Value, v => option.Value = v);

    private FluentComboBox Choice(UserRadioGroup group)
    {
        FluentComboBox choice = new();
        choice.Items.AddRange(group.Texts.ToArray<object>());
        choice.SelectedIndexChanged += (_, _) =>
        {
            if (!_syncing && choice.SelectedIndex >= 0)
                group.Value = choice.SelectedIndex;
        };
        _sync.Add(() => choice.SelectedIndex = group.Value);
        return choice;
    }

    private ToolbarRow Row(params Control[] controls)
    {
        ToolbarRow row = new() { OnSurface = true, Height = LogicalToDeviceUnits(32) };
        row.Controls.AddRange(controls);
        return row;
    }
}
