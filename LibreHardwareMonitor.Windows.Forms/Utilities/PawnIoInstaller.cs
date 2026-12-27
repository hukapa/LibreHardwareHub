// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using PawnIoDriver = LibreHardwareMonitor.PawnIo.PawnIo;

namespace LibreHardwareMonitor.Windows.Forms.Utilities;

/// <summary>Offers to install or update the PawnIO driver, without which the motherboard and the CPU show few sensors.</summary>
public static class PawnIoInstaller
{
    private const string SetupFile = "PawnIO_setup.exe";

    private static readonly Version MinimumVersion = new(2, 0, 0, 0);

    /// <summary>Asks the user when the driver is missing or too old; does nothing otherwise.</summary>
    public static void OfferIfNeeded()
    {
        if (PawnIoDriver.IsInstalled && PawnIoDriver.Version >= MinimumVersion)
            return;

        string question = PawnIoDriver.IsInstalled
            ? L("O driver PawnIO está desatualizado. Quer atualizá-lo agora?")
            : L("O driver de baixo nível PawnIO não está instalado.\n\nQuer instalá-lo agora para ler todos os sensores da motherboard e do processador?");

        if (MessageBox.Show(question, AppInfo.Name, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK)
            Install();
    }

    private static void Install()
    {
        string shipped = Path.Combine(AppInfo.ExeDirectory, SetupFile);
        string path;
        byte[] extractedHash = null;
        bool isTemporary = false;

        if (File.Exists(shipped))
        {
            path = shipped;
        }
        else
        {
            path = Extract(out extractedHash);
            isTemporary = !string.IsNullOrEmpty(path);
        }

        if (string.IsNullOrEmpty(path))
            return;

        try
        {
            // An extracted copy lives in the temp folder, which other programs of this user can write to: it is held open
            // without write access and checked against the embedded installer until the installer has finished.
            using FileStream guard = extractedHash != null ? VerifiedFile.OpenVerified(path, extractedHash) : null;

            // The installer requires elevation; ShellExecute with "runas" triggers UAC
            // instead of failing with ERROR_ELEVATION_REQUIRED (740) when not elevated.
            var startInfo = new ProcessStartInfo(path, "-install") { UseShellExecute = true, Verb = "runas" };
            using Process process = Process.Start(startInfo);
            process?.WaitForExit();
        }
        catch (InvalidDataException)
        {
            MessageBox.Show(L("O instalador do driver PawnIO mudou depois de ser extraído e não foi executado."), AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            // ERROR_CANCELLED: o utilizador recusou o prompt de UAC; continua sem o PawnIO.
        }
        catch (Win32Exception ex)
        {
            MessageBox.Show(L($"Falha ao instalar o driver PawnIO: {ex.Message}"), AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            if (isTemporary && !string.IsNullOrEmpty(path))
            {
                try
                {
                    // The folder belongs to this extraction alone, with a name nobody can guess: it goes away with the installer.
                    Directory.Delete(Path.GetDirectoryName(path), true);
                }
                catch (IOException)
                { }
                catch (UnauthorizedAccessException)
                { }
            }
        }
    }

    // The embedded copy, placed in the temp folder to run from there.
    private static string Extract(out byte[] sha256)
    {
        sha256 = null;

        try
        {
            using Stream resourceStream = typeof(PawnIoInstaller).Assembly.GetManifestResourceStream("LibreHardwareMonitor.Windows.Forms.Resources." + SetupFile);
            if (resourceStream == null)
                return null;

            using MemoryStream content = new();
            resourceStream.CopyTo(content);
            byte[] bytes = content.ToArray();

            // A folder with a random name and CreateNew: nothing planted beforehand can be reused, followed or predicted.
            string directory = Path.Combine(Path.GetTempPath(), "LibreHardwareHub_PawnIO_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string destination = Path.Combine(directory, SetupFile);
            using (FileStream fileStream = new(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                fileStream.Write(bytes, 0, bytes.Length);

            sha256 = System.Security.Cryptography.SHA256.HashData(bytes);
            return destination;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
