// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;

namespace LibreHardwareMonitor.Windows.Forms.Utilities.History;

/// <summary>Incident detection on top of the recorder (rules and process names come with the rule catalog).</summary>
public sealed partial class TelemetryHistoryService
{
    private partial void OnSample(DateTime utc, double seconds, in SampleContext context)
    {
    }

    private partial void ResetRules()
    {
    }

    private partial void ReleaseRules()
    {
    }

    private partial string ResolveProcessName(int pid) => null;
}
