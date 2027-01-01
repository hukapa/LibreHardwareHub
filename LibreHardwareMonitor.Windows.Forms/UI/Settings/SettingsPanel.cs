// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Icons;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.UI.Updates;
using LibreHardwareMonitor.Windows.Forms.Utilities;

namespace LibreHardwareMonitor.Windows.Forms.UI.Settings;

/// <summary>
/// "Definicoes" tool page, one tab per subject: startup and appearance, what is read, the history, its data, the CSV log and
/// the updates.
/// Built on first use (nothing is allocated until the page is opened).
/// </summary>
public sealed partial class SettingsPanel : UserControl, IThemedControl
{
    private static readonly (string Id, string Text)[] Themes =
    {
        ("auto", L("Automático (Windows)")),
        ("dark", L("Escuro")),
        ("black", L("Preto OLED")),
        ("light", L("Claro"))
    };

    private readonly SettingsContext _context;

    // Re-reads every control from the options (page shown again).
    private readonly List<Action> _sync = new();
    private readonly StackPanel _page;
    private readonly ScrollHost _host;
    private readonly NoteLabel _statusNote;
    private readonly FluentButton _checkButton;
    private readonly FluentButton _viewButton;
    private bool _syncing;

    public SettingsPanel(SettingsContext context)
    {
        _context = context;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Dock = DockStyle.Fill;

        _statusNote = new NoteLabel(context.Updates.StatusText);
        _checkButton = PageMetrics.FitButton(new FluentButton { Text = L("Procurar atualizações agora"), Variant = FluentButtonVariant.Accent });
        _viewButton = PageMetrics.FitButton(new FluentButton { Text = L("Ver atualização") });

        int gap = LogicalToDeviceUnits(PageMetrics.Gap);
        _page = new StackPanel { Gap = 0, Padding = new Padding(0, gap, 0, gap) };
        _host = new ScrollHost(_page) { Dock = DockStyle.Fill };
        AddTab(L("Geral"), FluentIcons.ForSensorType(SensorType.Control), BuildStartupCard(), BuildAppearanceCard());
        AddTab(L("Sensores"), FluentIcons.ForSensorType(SensorType.Temperature), BuildReadingCard());
        AddTab(L("Histórico"), FluentIcons.Statistics, BuildHistoryCard());
        AddTab(L("Dados guardados"), FluentIcons.ForSensorType(SensorType.Data), BuildDataCard());
        AddTab(L("Registo CSV"), FluentIcons.ReleaseNotes, BuildLogCard());
        AddTab(L("Atualizações"), FluentIcons.ForSensorType(SensorType.Throughput), BuildUpdatesCard());
        _tabBar.SetItems(_tabs.Select(t => t.Title).ToArray(), _tabs.Select(t => t.Icon).ToArray(), 0);
        _tabBar.SelectionChanged += (_, _) => ShowTab(_tabBar.SelectedIndex);

        _search = new SearchBox { Placeholder = L("Procurar uma definição"), Width = LogicalToDeviceUnits(SearchLogicalWidth), Tag = PageMetrics.AlignRight };
        _suggestions = new SuggestionList(_search, L("Nenhuma definição com essas palavras"));
        _search.SearchChanged += (_, _) => UpdateSuggestions();
        _search.SearchKeyDown += OnSearchKeyDown;
        _search.Enter += (_, _) => UpdateSuggestions();
        _search.Leave += (_, _) => _suggestions.Close();
        _suggestions.Chosen += index => GoTo(_found[index]);

        ToolbarRow head = new() { Dock = DockStyle.Top, Height = LogicalToDeviceUnits(40), Padding = new Padding(0, 0, 0, LogicalToDeviceUnits(4)) };
        head.Controls.Add(new GroupHeader { PageTitle = true, Icon = FluentIcons.Settings, Text = L("Definições"), Tag = PageMetrics.Fill });
        head.Controls.Add(_search);

        // Docking runs from the back of the z-order; the suggestions float over the page.
        Controls.AddRange(new Control[] { _suggestions, _host, _tabBar, head });

        context.Updates.StatusChanged += OnUpdateStatusChanged;
        ApplyTheme(Theme.Current);
        SyncState();
    }

    /// <summary>Re-reads the options into the controls.</summary>
    public void SyncState()
    {
        _syncing = true;
        foreach (Action sync in _sync)
            sync();

        _syncing = false;
        UpdateUpdateControls();
    }

    public void ApplyTheme(Theme theme)
    {
        BackColor = theme.BackgroundColor;
        foreach (Control child in Controls)
            theme.Apply(child);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible)
        {
            SyncState();
            return;
        }

        _search.Clear();
        _suggestions.Close();
        ClearMark();
    }

    private void OnUpdateStatusChanged(object sender, EventArgs e)
    {
        if (IsDisposed)
            return;

        if (InvokeRequired)
            BeginInvoke(new Action(UpdateUpdateControls));
        else
            UpdateUpdateControls();
    }

    private void UpdateUpdateControls()
    {
        UpdateService updates = _context.Updates;
        _statusNote.Text = updates.StatusText;
        _checkButton.Enabled = !updates.IsChecking;
        _viewButton.Visible = updates.Latest != null;
        if (updates.Latest != null)
        {
            _viewButton.Text = L($"Ver v{updates.Latest.VersionText}");
            PageMetrics.FitButton(_viewButton);
        }

        _viewButton.Parent?.PerformLayout();
        _page.PerformLayout();
    }

    private Control BuildStartupCard() => Stack(Card(L("Arranque e fecho")),
        new SettingRow(L("Iniciar com o Windows"), _context.StartupAvailable ? L("Arranque automático sem pedido de administrador (UAC)") : L("Indisponível neste sistema"),
            Toggle(() => _context.Startup.Value, v => _context.Startup.Value = v, _context.StartupAvailable)) { Keywords = L("arrancar ligar pc login automático autostart") },
        new SettingRow(L("Iniciar minimizado na bandeja"), L("A janela não abre ao arrancar"), Toggle(_context.StartMinimized)) { Keywords = L("escondido segundo plano tray") },
        new SettingRow(L("Fechar para a bandeja"), L("Para sair: botão direito no ícone da bandeja"), Toggle(_context.MinimizeOnClose)) { Keywords = L("minimizar sair segundo plano tray") });

    private Control BuildAppearanceCard()
    {
        FluentComboBox theme = new();
        foreach ((string _, string text) in Themes)
            theme.Items.Add(text);
        theme.SelectedIndexChanged += (_, _) =>
        {
            if (!_syncing && theme.SelectedIndex >= 0)
                _context.SetTheme(Themes[theme.SelectedIndex].Id);
        };
        _sync.Add(() => theme.SelectedIndex = Math.Max(0, Array.FindIndex(Themes, t => t.Id == _context.GetTheme())));

        List<string> languages = Loc.Available();
        FluentComboBox language = new();
        language.Items.Add(L("Automático (Windows)"));
        foreach (string name in languages)
            language.Items.Add(Loc.NativeName(name));
        language.SelectedIndexChanged += (_, _) =>
        {
            if (_syncing || language.SelectedIndex < 0)
                return;

            _context.SetLanguage(language.SelectedIndex == 0 ? Loc.Automatic : languages[language.SelectedIndex - 1]);
            SyncState();
        };
        _sync.Add(() => language.SelectedIndex = languages.IndexOf(_context.GetLanguage()) + 1);

        FluentComboBox unit = new();
        unit.Items.Add("Celsius (°C)");
        unit.Items.Add("Fahrenheit (°F)");
        unit.SelectedIndexChanged += (_, _) =>
        {
            if (!_syncing && unit.SelectedIndex >= 0)
                _context.SetUnit((TemperatureUnit)unit.SelectedIndex);
        };
        _sync.Add(() => unit.SelectedIndex = (int)_context.GetUnit());

        return Stack(Card(L("Aparência e idioma")),
            new SettingRow(L("Idioma"), L("A aplicação reinicia para mudar de idioma"), language) { Keywords = L("língua tradução language") },
            new SettingRow(L("Tema da interface"), L("Aplica-se de imediato"), theme) { Keywords = L("cores aspeto modo noturno dark mode") },
            new SettingRow(L("Unidade de temperatura"), L("Janela, bandeja e gráficos"), unit) { Keywords = L("graus") });
    }

    private Control BuildUpdatesCard()
    {
        SettingRow installed = new(L("Versão instalada"), AppInfo.IsPortable ? L("Modo portátil") : L("Modo instalado"), null) { Keywords = L("número da versão") };
        installed.SetValue($"v{AppInfo.Version}");

        _checkButton.Click += OnCheckNow;
        _viewButton.Click += (_, _) => _context.Updates.ShowDialog(FindForm());
        _viewButton.Visible = false;
        FluentButton about = PageMetrics.FitButton(new FluentButton { Text = L("Sobre") });
        about.Click += (_, _) =>
        {
            using AboutBox box = new();
            box.ShowDialog(FindForm());
        };

        return Stack(Card(L("Atualizações"), L("Uma única consulta às Releases do GitHub, sem serviços em segundo plano.")),
            installed,
            new SettingRow(L("Procurar atualizações no arranque"), L("Seis segundos depois de abrir, uma única vez"),
                Toggle(() => _context.Updates.CheckOnStartup, v => _context.Updates.CheckOnStartup = v)) { Keywords = L("nova versão update") },
            new SettingRow(L("Descarregar atualizações automaticamente"), L("Descarrega em segundo plano e pergunta se quer reiniciar"),
                Toggle(() => _context.Updates.AutoDownload, v => _context.Updates.AutoDownload = v)) { Keywords = L("nova versão update instalar") },
            new SettingRow(L("Procurar agora"), L("Consulta o GitHub imediatamente"), Row(_checkButton, _viewButton)) { Keywords = L("nova versão update instalar") },
            new SettingRow(L("Projeto e licença"), L("Página do projeto e licença de código aberto"), Row(about)) { Keywords = L("sobre autores github ajuda") },
            _statusNote);
    }

    private async void OnCheckNow(object sender, EventArgs e)
    {
        UpdateService updates = _context.Updates;
        _checkButton.Enabled = false;
        bool found = await updates.CheckAsync();
        if (IsDisposed)
            return;

        UpdateUpdateControls();
        if (found)
            updates.ShowDialog(FindForm());
    }

    // On/off switch: an accent button that reads "Ativado" or "Desativado", wrapped in a row so the setting row does not stretch it.
    private ToolbarRow Toggle(Func<bool> get, Action<bool> set, bool enabled = true)
    {
        FluentButton button = PageMetrics.FitButton(new FluentButton { Text = L("Desativado"), Enabled = enabled });
        void Refresh()
        {
            bool on = get();
            button.Text = on ? L("Ativado") : L("Desativado");
            button.IsActive = on;
        }

        button.Click += (_, _) =>
        {
            set(!get());
            Refresh();
        };
        _sync.Add(Refresh);

        return Row(button);
    }

    private static FluentSectionCard Card(string title, string subtitle = "") => new() { Title = title, Subtitle = subtitle, AutoHeight = true };

    private static Control Stack(FluentSectionCard card, params Control[] rows)
    {
        foreach (SettingRow row in rows.OfType<SettingRow>())
        {
            row.EditorAtEnd = true;
            row.ShowDivider = row != rows[0];
        }

        StackPanel stack = new() { Dock = DockStyle.Top, Gap = 0, OnSurface = true };
        stack.Controls.AddRange(rows);
        card.Controls.Add(stack);
        return card;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _context.Updates.StatusChanged -= OnUpdateStatusChanged;

        base.Dispose(disposing);
    }
}
