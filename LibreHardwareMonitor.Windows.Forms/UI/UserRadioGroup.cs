// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// Partial Copyright (C) Michael Möller <mmoeller@openhardwaremonitor.org> and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using LibreHardwareMonitor.Windows.Forms.Utilities;

namespace LibreHardwareMonitor.Windows.Forms.UI;

/// <summary>An option with several choices, of which one is taken; the position of the choice is what is saved.</summary>
public class UserRadioGroup
{
    private readonly string _name;
    private readonly PersistentSettings _settings;
    private int _value;
    private event EventHandler _changed;

    public UserRadioGroup(string name, int value, string[] texts, PersistentSettings settings)
    {
        _settings = settings;
        _name = name;
        Texts = texts;
        _value = Math.Clamp(settings.GetValue(name, value), 0, texts.Length - 1);
    }

    /// <summary>What the user reads for each choice.</summary>
    public IReadOnlyList<string> Texts { get; }

    public int Value
    {
        get { return _value; }
        set
        {
            if (_value != value)
            {
                _value = value;
                _settings.SetValue(_name, value);
                _changed?.Invoke(this, null);
            }
        }
    }

    public event EventHandler Changed
    {
        add
        {
            _changed += value;
            _changed?.Invoke(this, null);
        }
        remove
        {
            _changed -= value;
        }
    }
}
