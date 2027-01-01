// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;

namespace LibreHardwareMonitor.Windows.Forms.UI.Settings;

/// <summary>Tabs of the page and the search that covers all of them.</summary>
public sealed partial class SettingsPanel
{
    private const int SearchLogicalWidth = 320;
    private const int SuggestionsLogicalWidth = 460;
    private const int MaximumSuggestions = 7;

    private readonly List<(string Title, Image Icon, StackPanel Page)> _tabs = new();
    private readonly PageTabs _tabBar = new() { Dock = DockStyle.Top };
    private readonly SearchBox _search;
    private readonly SuggestionList _suggestions;
    private SettingsSearch _index;
    private List<SettingEntry> _found = new();
    private string _foundFor;
    private SettingRow _marked;

    /// <summary>Puts the keyboard in the search field of the page.</summary>
    public void FocusSearch() => _search.FocusSearch();

    private void AddTab(string title, Image icon, params Control[] cards)
    {
        StackPanel page = new() { Gap = PageMetrics.Gap, Visible = _tabs.Count == 0 };
        page.Controls.AddRange(cards);
        _tabs.Add((title, icon, page));
        _page.Controls.Add(page);
    }

    private void ShowTab(int index)
    {
        ClearMark();
        _page.SuspendLayout();
        for (int i = 0; i < _tabs.Count; i++)
            _tabs[i].Page.Visible = i == index;

        _host.Position = 0;
        _page.ResumeLayout(true);
    }

    private void UpdateSuggestions()
    {
        string query = _search.Query;
        _foundFor = query;
        if (query.Length == 0)
        {
            _suggestions.Close();
            return;
        }

        _index ??= BuildIndex();
        _found = _index.Find(query, MaximumSuggestions);

        int width = Math.Min(LogicalToDeviceUnits(SuggestionsLogicalWidth), Width);
        Rectangle field = RectangleToClient(_search.RectangleToScreen(_search.ClientRectangle));
        _suggestions.SetBounds(Math.Max(0, field.Right - width), field.Bottom + LogicalToDeviceUnits(4), width, 0, BoundsSpecified.Location | BoundsSpecified.Width);
        _suggestions.Open(_found.ConvertAll(e => new Suggestion(_tabs[e.Tab].Icon, e.Row.Title, e.Row.Description, _tabs[e.Tab].Title)));
    }

    private SettingsSearch BuildIndex()
    {
        SettingsSearch index = new();
        for (int i = 0; i < _tabs.Count; i++)
        {
            foreach (SettingRow row in RowsOf(_tabs[i].Page))
                index.Add(row, i, _tabs[i].Title);
        }

        return index;

        static IEnumerable<SettingRow> RowsOf(Control parent) => parent.Controls.Cast<Control>().SelectMany(c => c is SettingRow row ? new[] { row } : RowsOf(c));
    }

    // The arrows and Enter belong to the suggestions. Enter may come before the field told that its text changed.
    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode is not (Keys.Up or Keys.Down or Keys.Enter))
            return;

        if (!_suggestions.IsOpen || _foundFor != _search.Query)
        {
            UpdateSuggestions();
            e.Handled = e.KeyCode != Keys.Enter || !_suggestions.IsOpen;
            if (e.Handled)
                return;
        }

        e.Handled = _suggestions.HandleKey(e.KeyCode);
    }

    // Opens the tab of an option, brings it into view, marks it and leaves the keyboard on it.
    private void GoTo(SettingEntry entry)
    {
        _search.Clear();
        _tabBar.Choose(entry.Tab);
        ClearMark();

        int margin = LogicalToDeviceUnits(PageMetrics.Gap);
        int top = _page.PointToClient(entry.Row.PointToScreen(Point.Empty)).Y;
        _host.ScrollIntoView(top - margin, top + entry.Row.Height + margin);

        _marked = entry.Row;
        _marked.Highlighted = true;
        if (!_marked.FocusEditor())
            _tabBar.Focus();

        _marked.Leave += OnMarkedLeave;
    }

    private void OnMarkedLeave(object sender, EventArgs e) => ClearMark();

    private void ClearMark()
    {
        if (_marked == null)
            return;

        _marked.Leave -= OnMarkedLeave;
        _marked.Highlighted = false;
        _marked = null;
    }
}
