// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

namespace LibreHardwareMonitor.Windows.Forms.UI.FanControl;

/// <summary>
/// Decides whether a header really has a fan with an RPM signal. Other programs (Armoury Crate, for example) use the
/// same Super I/O chip, and now and then one reading comes back corrupted on every header at once. A single non-zero
/// value therefore proves nothing: the rotation must last before "0 RPM" may be reported as a stopped fan.
/// </summary>
public sealed class FanSpinConfirmation
{
    /// <summary>Readings at or below this count as not spinning.</summary>
    public const float SpinRpm = 50.0f;

    private const long ConfirmMs = 10000;
    private const int ConfirmSamples = 3;

    private long _sinceMs;
    private int _samples;

    /// <summary>Sustained rotation was seen at least once.</summary>
    public bool Confirmed { get; private set; }

    /// <summary>Adds one reading and returns <see cref="Confirmed" />.</summary>
    public bool Observe(float? rpm, long nowMs)
    {
        if (Confirmed)
            return true;

        if (!(rpm > SpinRpm))
        {
            _samples = 0;
            return false;
        }

        if (_samples++ == 0)
            _sinceMs = nowMs;

        Confirmed = _samples >= ConfirmSamples && nowMs - _sinceMs >= ConfirmMs;
        return Confirmed;
    }
}
