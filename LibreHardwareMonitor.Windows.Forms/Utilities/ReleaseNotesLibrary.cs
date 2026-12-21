// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace LibreHardwareMonitor.Windows.Forms.Utilities;

/// <summary>
/// Every version with notes, newest first: the changelog embedded in the application, completed by the GitHub Releases
/// (newer versions, and the notes as they were published) when they can be read.
/// </summary>
public static class ReleaseNotesLibrary
{
    private const int MaxReleases = 30;

    /// <summary>The embedded versions together with the published ones; null when GitHub cannot be reached.</summary>
    public static async Task<List<ReleaseNoteEntry>> LoadOnlineAsync(CancellationToken ct)
    {
        try
        {
            return Merge(ReleaseNotes.LoadEmbedded(), await AppUpdater.GetHistoryAsync(MaxReleases, ct));
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or IOException or InvalidOperationException)
        {
            return null;
        }
    }

    public static List<ReleaseNoteEntry> Merge(List<ReleaseNoteEntry> embedded, List<UpdateReleaseInfo> releases)
    {
        SortedDictionary<Version, ReleaseNoteEntry> byVersion = new(Comparer<Version>.Create((a, b) => b.CompareTo(a)));
        foreach (ReleaseNoteEntry entry in embedded)
        {
            if (AppUpdater.ParseVersion(entry.Version) is { } version)
                byVersion.TryAdd(version, entry);
        }

        foreach (UpdateReleaseInfo release in releases)
        {
            byVersion.TryGetValue(release.Version, out ReleaseNoteEntry local);
            ReleaseNoteEntry entry = ReleaseNotes.FromBody("v" + release.VersionText, local?.Date ?? release.PublishedAt, release.Body);
            entry.Url = AppUpdater.ReleasePage(release.Tag);

            // Bodies copied from the changelog start with its "vX.Y.Z - date" title, already shown by the window.
            if (entry.Lines.Count > 0 && entry.Lines[0].IsHeading && entry.Lines[0].Text.TrimStart('v', 'V').StartsWith(release.VersionText, StringComparison.Ordinal))
                entry.Lines.RemoveAt(0);

            // A release published without notes borrows the ones of the embedded changelog.
            if (entry.Lines.Count == 0 && local != null)
                entry.Lines.AddRange(local.Lines);

            byVersion[release.Version] = entry;
        }

        return new List<ReleaseNoteEntry>(byVersion.Values);
    }
}
