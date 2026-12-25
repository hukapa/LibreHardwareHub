// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace LibreHardwareMonitor.Windows.Forms.Utilities.Localization;

/// <summary>
/// Receives the parts of L($"..."). In Portuguese it formats exactly like a normal interpolated string; in English it also
/// builds the key ("Hoje: {0}") to find the sentence, which may order the values differently.
/// </summary>
[InterpolatedStringHandler]
public ref struct LocText
{
    private readonly StringBuilder _key;
    private readonly string[] _values;
    private DefaultInterpolatedStringHandler _text;
    private int _count;

    public LocText(int literalLength, int formattedCount)
    {
        if (Loc.IsSource)
        {
            _text = new DefaultInterpolatedStringHandler(literalLength, formattedCount, Loc.Culture);
            return;
        }

        _key = new StringBuilder(literalLength + (formattedCount * 3));
        _values = new string[formattedCount];
    }

    public void AppendLiteral(string value)
    {
        if (_key == null)
            _text.AppendLiteral(value);
        else
            _key.Append(value.Replace("{", "{{").Replace("}", "}}"));
    }

    public void AppendFormatted<T>(T value) => AppendFormatted(value, null);

    public void AppendFormatted<T>(T value, string format)
    {
        if (_key == null)
        {
            _text.AppendFormatted(value, format);
            return;
        }

        _key.Append('{').Append(_count).Append('}');
        _values[_count++] = value is IFormattable formattable ? formattable.ToString(format, Loc.Culture) : value?.ToString();
    }

    public override string ToString() => _key == null ? _text.ToStringAndClear() : string.Format(CultureInfo.InvariantCulture, Loc.L(_key.ToString()), _values);
}
