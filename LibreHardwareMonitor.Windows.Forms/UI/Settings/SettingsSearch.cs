// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;

namespace LibreHardwareMonitor.Windows.Forms.UI.Settings;

/// <summary>An option of the settings that can be found, and the tab it is on.</summary>
internal sealed record SettingEntry(SettingRow Row, int Tab);

/// <summary>
/// Finds options by any word of their name, description, choices, keywords or tab, in any order and without minding accents
/// or capitals. The texts are prepared once, when the user searches for the first time.
/// </summary>
internal sealed class SettingsSearch
{
    private const int MinimumInsideWord = 3;

    private readonly List<(SettingEntry Entry, string Title, string Words)> _index = new();

    public void Add(SettingRow row, int tab, string place)
    {
        StringBuilder words = new();
        words.Append(row.Description).Append(' ').Append(row.Keywords).Append(' ').Append(place);
        if (row.Editor is ComboBox choices)
        {
            foreach (object choice in choices.Items)
                words.Append(' ').Append(choice);
        }

        _index.Add((new SettingEntry(row, tab), Normalize(row.Title), Normalize(words.ToString())));
    }

    /// <summary>The options that match every word of the query, the closest ones first.</summary>
    public List<SettingEntry> Find(string query, int count)
    {
        string[] terms = Normalize(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (terms.Length == 0)
            return new List<SettingEntry>();

        return _index
            .Select(i => (i.Entry, Distance: Distance(i.Title, i.Words, terms)))
            .Where(i => i.Distance >= 0)
            .OrderBy(i => i.Distance)
            .Take(count)
            .Select(i => i.Entry)
            .ToList();
    }

    // 0 is a name that starts with the word; -1 means that one of the words is nowhere.
    private static int Distance(string title, string words, string[] terms)
    {
        int total = 0;
        foreach (string term in terms)
        {
            string start = " " + term;
            bool inside = term.Length >= MinimumInsideWord;
            if (title.StartsWith(start, StringComparison.Ordinal))
                continue;

            if (title.Contains(start, StringComparison.Ordinal))
                total += 1;
            else if (inside && title.Contains(term, StringComparison.Ordinal))
                total += 2;
            else if (words.Contains(start, StringComparison.Ordinal))
                total += 4;
            else if (inside && words.Contains(term, StringComparison.Ordinal))
                total += 8;
            else
                return -1;
        }

        return total;
    }

    // Lower case, without accents, and every word after exactly one space.
    private static string Normalize(string text)
    {
        StringBuilder result = new(text.Length + 1);
        bool space = true;
        foreach (char c in text.Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(c))
            {
                if (space)
                    result.Append(' ');

                result.Append(char.ToLowerInvariant(c));
                space = false;
            }
            else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                space = true;
            }
        }

        return result.ToString();
    }
}
