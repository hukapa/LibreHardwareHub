// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Icons;
using LibreHardwareMonitor.Windows.Forms.UI.Updates;
using LibreHardwareMonitor.Windows.Forms.Utilities;

namespace LibreHardwareMonitor.Windows.Forms.UI;

/// <summary>"Novidades" icon of the navigation pane: opens the release notes, with a dot until the ones of this version are seen.</summary>
public sealed partial class MainForm
{
    private const string SeenNotesSettingKey = "notes.seenVersion";

    private SidebarItem _releaseNotesItem;

    private SidebarItem CreateReleaseNotesItem()
    {
        _releaseNotesItem = new SidebarItem(L("Novidades"), FluentIcons.ReleaseNotes, "release_notes", footer: true, shortcut: "Ctrl+9", isAction: true)
        {
            Highlight = _settings.GetValue(SeenNotesSettingKey, string.Empty) != AppInfo.Version
        };
        return _releaseNotesItem;
    }

    private void ShowReleaseNotes()
    {
        _settings.SetValue(SeenNotesSettingKey, AppInfo.Version);
        if (_releaseNotesItem != null)
            _releaseNotesItem.Highlight = false;
        _sidebar.Invalidate();

        using ReleaseNotesDialog dialog = new();
        dialog.ShowDialog(this);
    }
}
