// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Threading;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities;

namespace LibreHardwareMonitor.Windows.Forms.UI.Updates;

/// <summary>
/// "Novidades" window: the versions on the left and the changes of the chosen one on the right. Opens at once with the
/// notes embedded in the application and adds the ones published on GitHub when they arrive.
/// </summary>
public sealed class ReleaseNotesDialog : Form
{
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-PT");

    private readonly CancellationTokenSource _cancellation = new();
    private readonly VersionList _versions = new();
    private readonly ScrollHost _versionsHost;
    private readonly Label _title;
    private readonly Label _date;
    private readonly ReleaseNotesView _notes = new() { ShowVersion = false };
    private readonly ScrollHost _notesHost;
    private readonly Label _source;
    private readonly FluentButton _newer;
    private readonly FluentButton _older;
    private readonly FluentButton _web;
    private List<ReleaseNoteEntry> _entries;

    public ReleaseNotesDialog()
    {
        Theme theme = Theme.Current;
        Text = "Novidades";
        FormBorderStyle = FormBorderStyle.Sizable;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;
        Icon = EmbeddedResources.AppIcon;
        BackColor = theme.BackgroundColor;
        ForeColor = theme.ForegroundColor;
        Font = FluentStyle.UiFont;
        AutoScaleMode = AutoScaleMode.None; // sizes below are already in device units
        ClientSize = new Size(LogicalToDeviceUnits(860), LogicalToDeviceUnits(600));
        MinimumSize = new Size(LogicalToDeviceUnits(640), LogicalToDeviceUnits(420));
        int pad = LogicalToDeviceUnits(16);
        Padding = new Padding(pad);

        _versionsHost = new ScrollHost(_versions) { Dock = DockStyle.Left, Width = LogicalToDeviceUnits(210) };
        _versions.SelectionChanged += (_, _) => ShowSelected();

        _title = new Label { AutoSize = false, Dock = DockStyle.Top, Height = FluentStyle.DisplayFont.Height, Font = FluentStyle.DisplayFont, ForeColor = theme.ForegroundColor, UseMnemonic = false };
        _date = new Label { AutoSize = false, Dock = DockStyle.Top, Height = FluentStyle.UiFont.Height + LogicalToDeviceUnits(12), Font = FluentStyle.UiFont, ForeColor = theme.MutedForegroundColor, UseMnemonic = false };
        _notes.OnSurface = false;
        _notesHost = new ScrollHost(_notes) { Dock = DockStyle.Fill };
        Panel content = new() { Dock = DockStyle.Fill, BackColor = theme.BackgroundColor, Padding = new Padding(LogicalToDeviceUnits(24), 0, 0, 0) };
        content.Controls.Add(_notesHost);
        content.Controls.Add(_date);
        content.Controls.Add(_title);

        _source = new Label { AutoSize = false, Height = FluentStyle.UiFontSmall.Height + 4, Font = FluentStyle.UiFontSmall, AutoEllipsis = true, Tag = PageMetrics.Fill };
        FluentButton close = PageMetrics.FitButton(new FluentButton { Text = "Fechar", Variant = FluentButtonVariant.Accent, Tag = PageMetrics.AlignRight });
        close.Click += (_, _) => Close();
        _web = PageMetrics.FitButton(new FluentButton { Text = "Ver no GitHub", Tag = PageMetrics.AlignRight });
        _web.Click += (_, _) => OpenWeb();
        _newer = PageMetrics.FitButton(new FluentButton { Text = "Mais recente" });
        _newer.Click += (_, _) => _versions.Select(_versions.SelectedIndex - 1);
        _older = PageMetrics.FitButton(new FluentButton { Text = "Mais antiga" });
        _older.Click += (_, _) => _versions.Select(_versions.SelectedIndex + 1);
        ToolbarRow footer = new() { Dock = DockStyle.Bottom, Height = LogicalToDeviceUnits(48), Padding = new Padding(0, LogicalToDeviceUnits(16), 0, 0) };
        footer.Controls.AddRange(new Control[] { _newer, _older, _source, close, _web });

        Controls.Add(content);
        Controls.Add(_versionsHost);
        Controls.Add(footer);
        _versionsHost.ApplyTheme(theme);
        _notesHost.ApplyTheme(theme);
        footer.ApplyTheme(theme);
        _title.BackColor = _date.BackColor = theme.BackgroundColor;
        _source.ForeColor = theme.MutedForegroundColor;

        KeyPreview = true;
        SetEntries(ReleaseNotesLibrary.Merge(ReleaseNotes.LoadEmbedded(), new List<UpdateReleaseInfo>()), AppInfo.Version);
        _source.Text = "A procurar versões mais recentes...";
        ActiveControl = _versions;
    }

    /// <summary>Selects the version when it exists, otherwise the newest one.</summary>
    internal void SetEntries(List<ReleaseNoteEntry> entries, string version)
    {
        _entries = entries;
        Version wanted = AppUpdater.ParseVersion(version);
        int index = entries.FindIndex(e => Equals(AppUpdater.ParseVersion(e.Version), wanted));
        _versions.SetEntries(entries, Math.Max(0, index));
        _versionsHost.PerformLayout();
        if (entries.Count == 0)
        {
            _title.Text = "Sem notas de versão";
            _notes.SetEntries(entries);
            _newer.Enabled = _older.Enabled = _web.Enabled = false;
        }
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        List<ReleaseNoteEntry> online = await ReleaseNotesLibrary.LoadOnlineAsync(_cancellation.Token);
        if (IsDisposed)
            return;

        if (online == null)
        {
            _source.Text = "Sem ligação ao GitHub: a mostrar as notas incluídas na aplicação";
            return;
        }

        _source.Text = string.Empty;
        SetEntries(online, _versions.SelectedIndex >= 0 ? _entries[_versions.SelectedIndex].Version : AppInfo.Version);
    }

    private void ShowSelected()
    {
        int index = _versions.SelectedIndex;
        ReleaseNoteEntry entry = _entries[index];
        string state = VersionList.StateOf(entry);
        _title.Text = entry.Version;
        _date.Text = (entry.Date?.ToString("d 'de' MMMM 'de' yyyy", Pt) ?? "Data desconhecida") +
                     (state == "Instalada" ? "  ·  a versão que está a usar" : state == "Nova" ? "  ·  mais recente do que a instalada" : string.Empty);
        _notes.SetEntries(new[] { entry }, "Esta versão não tem notas publicadas.");
        _notesHost.PerformLayout();
        _notesHost.ScrollIntoView(0, 0);
        _versionsHost.ScrollIntoView(index * _versions.RowHeight, (index + 1) * _versions.RowHeight);
        _newer.Enabled = index > 0;
        _older.Enabled = index < _entries.Count - 1;
        _web.Enabled = entry.Url != null;
    }

    private void OpenWeb()
    {
        if (_versions.SelectedIndex < 0 || _entries[_versions.SelectedIndex].Url is not { } url)
            return;

        try
        {
            using Process _ = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            _source.Text = "Não foi possível abrir o navegador";
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode != Keys.Escape)
            return;

        Close();
        e.Handled = true;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.Current.ApplyTitleBar(this);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cancellation.Cancel();
            _cancellation.Dispose();
        }

        base.Dispose(disposing);
    }
}
