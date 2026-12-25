// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

// L("texto") and Loc are used everywhere, so they need no import.
global using LibreHardwareMonitor.Windows.Forms.Utilities.Localization;
global using static LibreHardwareMonitor.Windows.Forms.Utilities.Localization.Loc;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.Json;

namespace LibreHardwareMonitor.Windows.Forms.Utilities.Localization;

/// <summary>
/// Language of the interface. The source code is written in Portuguese and that text is the key of the other languages, one
/// file each in Resources/Languages, named after its culture ("en-GB.json"). A new file is a new language in the settings.
/// Portuguese costs nothing, only the file of the chosen language is read, and a missing sentence stays in Portuguese.
/// The language is set once, before the first window: changing it restarts the application.
/// </summary>
public static class Loc
{
    public const string SettingKey = "ui.language";
    public const string Automatic = "auto";

    private const string Source = "pt-PT";
    private const string Fallback = "en-GB";
    private const string ResourcePrefix = "Languages.";

    // Formats and language chosen in Windows, read before Use changes the current culture.
    private static readonly CultureInfo[] Windows = { CultureInfo.CurrentUICulture, CultureInfo.CurrentCulture };

    private static Dictionary<string, string> s_table;

    /// <summary>Culture of the numbers and dates shown to the user.</summary>
    public static CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo(Source);

    /// <summary>True when the texts of the source code are shown as they are.</summary>
    internal static bool IsSource => s_table == null;

    /// <summary>Culture names of the languages the application has.</summary>
    public static List<string> Available()
    {
        List<string> languages = new() { Source };
        foreach (string name in Assembly.GetExecutingAssembly().GetManifestResourceNames())
        {
            if (name.StartsWith(ResourcePrefix, StringComparison.Ordinal))
                languages.Add(name[ResourcePrefix.Length..]);
        }

        return languages;
    }

    /// <summary>Name of a language in that language ("Português", "English"), so it can always be recognised.</summary>
    public static string NativeName(string language)
    {
        CultureInfo culture = CultureInfo.GetCultureInfo(language);
        return culture.TextInfo.ToTitleCase(culture.Parent.NativeName);
    }

    /// <summary>Applies a saved choice: "auto" follows Windows, anything else is the culture name of a language.</summary>
    public static void Use(string choice)
    {
        string language = Resolve(choice);
        if (language == Source)
            s_table = null;
        else if (IsSource || language != Culture.Name)
            s_table = Load(language);

        Culture = CultureInfo.GetCultureInfo(language);
        CultureInfo.DefaultThreadCurrentCulture = Culture;
        CultureInfo.CurrentCulture = Culture;
    }

    /// <summary>True when a choice gives the language already on screen, so nothing has to restart.</summary>
    public static bool IsCurrent(string choice) => Resolve(choice) == Culture.Name;

    /// <summary>The text in the chosen language.</summary>
    public static string L(string text) => s_table != null && s_table.TryGetValue(text, out string translated) ? translated : text;

    /// <summary>The same for a text with values: the key keeps them as {0}, {1}, ... in the order they appear.</summary>
    public static string L(LocText text) => text.ToString();

    private static string Resolve(string choice)
    {
        List<string> languages = Available();
        if (languages.Contains(choice))
            return choice;

        foreach (CultureInfo culture in Windows)
        {
            // An English Windows with the formats of another country belongs to someone from that country.
            string match = languages.Find(l => l != Fallback && l.StartsWith(culture.TwoLetterISOLanguageName + "-", StringComparison.Ordinal));
            if (match != null)
                return match;
        }

        return Fallback;
    }

    private static Dictionary<string, string> Load(string language)
    {
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourcePrefix + language);
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream);
    }
}
