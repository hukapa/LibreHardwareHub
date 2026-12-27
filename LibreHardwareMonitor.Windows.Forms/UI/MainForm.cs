// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// Partial Copyright (C) Michael Möller <mmoeller@openhardwaremonitor.org> and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Aga.Controls.Tree;
using Aga.Controls.Tree.NodeControls;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Hardware.Storage;
using LibreHardwareMonitor.Windows.Forms.UI.Dashboard;
using LibreHardwareMonitor.Windows.Forms.UI.FanControl;
using LibreHardwareMonitor.Windows.Forms.UI.Overlay;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.UI.Tuning;
using LibreHardwareMonitor.Windows.Forms.Utilities;

namespace LibreHardwareMonitor.Windows.Forms.UI;

public sealed partial class MainForm : Form
{
    private const string AutoTheme = "auto";
    private readonly UserOption _autoStart;
    private readonly Computer _computer;
    private readonly Logger _logger;
    private readonly UserOption _minimizeOnClose;
    private readonly PlotPanel _plotPanel;
    private readonly Node _root;
    private readonly PersistentSettings _settings;
    private readonly StartupManager _startupManager = new();
    private readonly SystemTray _systemTray;
    private readonly UnitManager _unitManager;
    private readonly UpdateVisitor _updateVisitor = new();
    private readonly FanControlEngine _fanControlEngine;
    private readonly GpuTuningEngine _gpuTuningEngine;
    private readonly CpuTuningEngine _cpuTuningEngine;
    private bool _isWorkingSetTrimmed;

    private int _delayCount;
    private Form _plotForm;
    private UserRadioGroup _plotLocation;
    private bool _selectionDragging;
    private IDictionary<ISensor, Color> _sensorPlotColors = new Dictionary<ISensor, Color>();
    private UserOption _showPlot;

    private static readonly string[] SavedColumns = { "Sensor", "Value", "Min", "Max" };

    public MainForm(PersistentSettings settings, bool forceVisible = false)
    {
        InitializeComponent();

        _settings = settings;
        InitializeHistory();

        _overlayConfig = new OverlayConfig();
        _overlayConfig.Load(_settings);
        _overlayTelemetry = new OverlayTelemetry(_overlayConfig);

        _unitManager = new UnitManager(_settings);

        // make sure the buffers used for double buffering are not disposed
        // after each draw call
        BufferedGraphicsManager.Current.MaximumBuffer = Screen.PrimaryScreen.Bounds.Size;

        splitContainer.Dock = DockStyle.Fill;
        InitializeShell();
        InitializeTitleBar();

        Text = AppInfo.Name;

        Font = FluentStyle.UiFont;
        treeView.Font = FluentStyle.UiFont;

        // Set the bounds immediately, so that our child components can be
        // properly placed.
        Bounds = new Rectangle
        {
            X = _settings.GetValue("mainForm.Location.X", Location.X),
            Y = _settings.GetValue("mainForm.Location.Y", Location.Y),
            Width = _settings.GetValue("mainForm.Width", 1100),
            Height = _settings.GetValue("mainForm.Height", 720)
        };

        Theme setTheme = Theme.All.FirstOrDefault(theme => _settings.GetValue("theme", "auto") == theme.Id);
        if (setTheme != null)
        {
            Theme.Current = setTheme;
        }
        else
        {
            Theme.SetAutoTheme();
        }

        _plotPanel = new PlotPanel(_settings, _unitManager) { Font = FluentStyle.UiFont, Dock = DockStyle.Fill };

        nodeCheckBox.IsVisibleValueNeeded += NodeCheckBox_IsVisibleValueNeeded;
        nodeTextBoxText.DrawText += NodeTextBoxText_DrawText;
        nodeTextBoxValue.DrawText += NodeTextBoxText_DrawText;
        nodeTextBoxMin.DrawText += NodeTextBoxText_DrawText;
        nodeTextBoxMax.DrawText += NodeTextBoxText_DrawText;
        nodeTextBoxText.EditorShowing += NodeTextBoxText_EditorShowing;

        for (int i = 1; i < treeView.Columns.Count; i++)
            treeView.Columns[i].Width = Math.Clamp(_settings.GetValue(ColumnWidthKey(i), treeView.Columns[i].Width), 20, 400);

        TreeModel treeModel = new();
        _root = new Node(Environment.MachineName) { Image = Icons.FluentIcons.Computer };

        treeModel.Nodes.Add(_root);
        treeView.Model = treeModel;

        _computer = new Computer(_settings);

        _fanControlEngine = new FanControlEngine(_computer, _settings);
        _fanControlPanel?.SetEngine(_fanControlEngine);

        _gpuTuningEngine = new GpuTuningEngine(_computer, _settings);
        _gpuTuningPanel?.SetEngine(_gpuTuningEngine);

        _cpuTuningEngine = new CpuTuningEngine(_computer, _settings);
        _cpuTuningPanel?.SetEngine(_cpuTuningEngine);

        _systemTray = new SystemTray(_computer, _settings, _unitManager);
        _systemTray.SetFanControlEngine(_fanControlEngine);

        // Fan faults (stalled fan, thermal emergency, lost sensor) must be seen even with the window hidden.
        _fanControlEngine.AlertsChanged += (_, _) =>
        {
            if (_fanControlEngine.CurrentAlerts.Count > 0)
                _systemTray.ShowWarning(L("Alerta de ventoinhas"), string.Join(Environment.NewLine, _fanControlEngine.CurrentAlerts));
        };
        _systemTray.HideShowCommand += HideShowClick;
        _systemTray.ExitCommand += ExitClick;

        if (Software.OperatingSystem.IsUnix)
        {
            // Unix
            treeView.RowHeight = Math.Max(treeView.RowHeight, 18);
            splitContainer.BorderStyle = BorderStyle.None;
            splitContainer.SplitterWidth = 4;
            treeView.BorderStyle = BorderStyle.Fixed3D;
            _plotPanel.BorderStyle = BorderStyle.Fixed3D;
        }
        else
        {
            // Windows
            treeView.RowHeight = Math.Max(treeView.Font.Height + LogicalToDeviceUnits(10), LogicalToDeviceUnits(26));
            treeView.ShowLines = false;
            treeView.ColumnHeaderLogicalHeight = 30;
        }

        treeView.ShowNodeToolTips = true;
        NodeToolTipProvider tooltipProvider = new();
        nodeTextBoxText.ToolTipProvider = tooltipProvider;
        nodeTextBoxValue.ToolTipProvider = tooltipProvider;
        _logger = new Logger(_computer);

        if (PawnIo.PawnIo.IsInstalled)
        {
            if (PawnIo.PawnIo.Version < new Version(2, 0, 0, 0))
            {
                DialogResult result = MessageBox.Show(
                    L("O driver PawnIO está desatualizado. Quer atualizá-lo agora?"),
                    AppInfo.Name,
                    MessageBoxButtons.OKCancel,
                    MessageBoxIcon.Question);
                if (result == DialogResult.OK)
                    InstallPawnIO();
            }
        }
        else
        {
            DialogResult result = MessageBox.Show(
                L("O driver de baixo nível PawnIO não está instalado.\n\nQuer instalá-lo agora para ler todos os sensores da motherboard e do processador?"),
                AppInfo.Name,
                MessageBoxButtons.OKCancel,
                MessageBoxIcon.Question);
            if (result == DialogResult.OK)
                InstallPawnIO();
        }

        _computer.Open();

        foreach (IHardware hardware in _computer.Hardware)
            SubHardwareAdded(hardware, _root);

        _computer.HardwareAdded += HardwareAdded;
        _computer.HardwareRemoved += HardwareRemoved;

        RefreshShell();

        static void InstallPawnIO()
        {
            string shipped = Path.Combine(AppInfo.ExeDirectory, "PawnIO_setup.exe");
            string path;
            byte[] extractedHash = null;
            bool isTemporary = false;

            if (File.Exists(shipped))
            {
                path = shipped;
            }
            else
            {
                path = ExtractPawnIO(out extractedHash);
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

        // The setup shipped next to the executable, or the embedded copy, placed in the temp folder to run from there.
        static string ExtractPawnIO(out byte[] sha256)
        {
            const string fileName = "PawnIO_setup.exe";
            sha256 = null;

            try
            {
                using Stream resourceStream = typeof(MainForm).Assembly.GetManifestResourceStream("LibreHardwareMonitor.Windows.Forms.Resources." + fileName);
                if (resourceStream == null)
                    return null;

                using MemoryStream content = new();
                resourceStream.CopyTo(content);
                byte[] bytes = content.ToArray();

                // A folder with a random name and CreateNew: nothing planted beforehand can be reused, followed or predicted.
                string directory = Path.Combine(Path.GetTempPath(), "LibreHardwareHub_PawnIO_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(directory);
                string destination = Path.Combine(directory, fileName);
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

        backgroundUpdater.DoWork += BackgroundUpdater_DoWork;
        backgroundUpdater.RunWorkerCompleted += BackgroundUpdater_RunWorkerCompleted;
        timer.Enabled = true;

        _startMinimized = new UserOption("startMinMenuItem", false, null, _settings);
        _minimizeOnClose = new UserOption("minCloseMenuItem", true, null, _settings);
        _systemTray.IsMainIconEnabled = true;

        _autoStart = new UserOption(null, _startupManager.Startup, null, _settings);
        _autoStart.Changed += delegate
        {
            try
            {
                _startupManager.Startup = _autoStart.Value;
            }
            catch (InvalidOperationException)
            {
                MessageBox.Show(L("Não foi possível alterar o arranque automático."),
                                L("Erro"),
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Error);

                _autoStart.Value = _startupManager.Startup;
            }
        };

        InitializeReadingOptions();
        InitializeTheme();
        InitializeTreeStyle();
        InitializePlotForm();
        InitializeListOptions(treeModel);
        SyncSensorHistoryTracking();
        InitializeSplitter();

        // From here on every option exists: the tray icon (created early) may now show or hide the window.
        _startupComplete = true;

        if (forceVisible || !_startMinimized.Value)
        {
            Show();
            BringToForeground();
        }

        // Create a handle, otherwise calling Close() does not fire FormClosed

        // Make sure the settings are saved when the user logs off
        Microsoft.Win32.SystemEvents.SessionEnded += delegate
        {
            FanControlEngine.RestoreAllControlsToDefault();
            _computer.Close();
            SaveConfiguration();
            _history?.Flush();
        };

        Microsoft.Win32.SystemEvents.PowerModeChanged += PowerModeChanged;

        ApplyAdaptivePolling();
        if (!backgroundUpdater.IsBusy)
            backgroundUpdater.RunWorkerAsync();

        InitializeUpdates();
    }

    private void BackgroundUpdater_DoWork(object sender, DoWorkEventArgs e)
    {
        _computer.Accept(_updateVisitor);
        _fanControlEngine?.Update();
        RecordHistory();

        if (_logSensors != null && _logSensors.Value && _delayCount >= 4)
            _logger.Log();

        if (_delayCount < 4)
            _delayCount++;
    }

    private void BackgroundUpdater_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
    {
        if (e.Error != null)
            return;

        bool isFormVisible = Visible && WindowState != FormWindowState.Minimized;
        if (isFormVisible)
        {
            if (_treeCard.Visible)
                treeView.Invalidate();

            _hardwareBentoPanel.UpdateTelemetry();
            _diskHealthPanel?.UpdateTelemetry();
            if (_fanControlPanel != null && _fanControlPanel.Visible)
                _fanControlPanel.UpdateTelemetry();
            if (_cpuTuningPanel != null && _cpuTuningPanel.Visible)
                _cpuTuningPanel.UpdateTelemetry();
            if (_gpuTuningPanel != null && _gpuTuningPanel.Visible)
                _gpuTuningPanel.UpdateTelemetry();

            if (_showPlot != null && _showPlot.Value)
                _plotPanel?.InvalidatePlot();

            WarmUpNextPage();
        }

        UpdateFpsMonitor();
        UpdateOverlay(isFormVisible);

        _systemTray?.Redraw();
    }

    private void PowerModeChanged(object sender, Microsoft.Win32.PowerModeChangedEventArgs eventArgs)
    {
        if (eventArgs.Mode == Microsoft.Win32.PowerModes.Suspend)
        {
            OnHistorySuspend();
        }
        else if (eventArgs.Mode == Microsoft.Win32.PowerModes.Resume)
        {
            _computer.Reset();
            OnHistoryResume();
        }
    }

    private void InitializeTheme()
    {
        treeContextMenu.Renderer = new ThemedToolStripRenderer();
        ThemedVScrollIndicator.AddToControl(treeView);
        ThemedHScrollIndicator.AddToControl(treeView);

        ApplyThemeChoice(_settings.GetValue("theme", AutoTheme));
        Theme.Current.Apply(this);
    }

    /// <summary>"auto" follows Windows; anything else is a theme id. An unknown choice falls back to "auto".</summary>
    private void ApplyThemeChoice(string choice)
    {
        Theme theme = Theme.All.Find(t => t.Id == choice);
        if (theme != null)
            Theme.Current = theme;
        else if (Theme.SupportsAutoThemeSwitching())
            Theme.SetAutoTheme();
        else
            Theme.Current = Theme.All[0];

        _settings.SetValue("theme", theme != null ? choice : AutoTheme);
        PlotSelectionChanged(this, EventArgs.Empty);
    }

    private void InsertSorted(IList<Node> nodes, HardwareNode node)
    {
        int i = 0;
        while (i < nodes.Count && nodes[i] is HardwareNode && ((HardwareNode)nodes[i]).Hardware.HardwareType <= node.Hardware.HardwareType)
            i++;

        nodes.Insert(i, node);
    }

    private void SubHardwareAdded(IHardware hardware, Node node)
    {
        HardwareNode hardwareNode = new(hardware, _settings, _unitManager);
        hardwareNode.PlotSelectionChanged += PlotSelectionChanged;
        InsertSorted(node.Nodes, hardwareNode);
        hardware.SensorAdded += TrackNewSensor;
        foreach (IHardware subHardware in hardware.SubHardware)
            SubHardwareAdded(subHardware, hardwareNode);
    }

    private void HardwareAdded(IHardware hardware)
    {
        SubHardwareAdded(hardware, _root);
        SyncSensorHistoryTracking();
        PlotSelectionChanged(this, null);
        RefreshShell();
    }

    private void HardwareRemoved(IHardware hardware)
    {
        List<HardwareNode> nodesToRemove = new();
        foreach (Node node in _root.Nodes)
        {
            if (node is HardwareNode hardwareNode && hardwareNode.Hardware == hardware)
                nodesToRemove.Add(hardwareNode);
        }

        foreach (HardwareNode hardwareNode in nodesToRemove)
        {
            _root.Nodes.Remove(hardwareNode);
            hardwareNode.PlotSelectionChanged -= PlotSelectionChanged;
        }

        PlotSelectionChanged(this, null);
        _updateVisitor.Reset();
        RefreshShell();
    }

    private void Timer_Tick(object sender, EventArgs e)
    {
        if (!backgroundUpdater.IsBusy)
            backgroundUpdater.RunWorkerAsync();
    }

    public void ApplyAdaptivePolling()
    {
        bool isFormVisible = Visible && WindowState != FormWindowState.Minimized;
        bool fanControlActive = _fanControlEngine != null && _fanControlEngine.HasActiveControls;
        bool overlayActive = _overlayForm != null && _overlayForm.Visible;
        _updateVisitor.ActiveFanControl = fanControlActive;

        if (isFormVisible)
        {
            _updateVisitor.LowPowerMode = false;
            timer.Interval = UpdateMilliseconds[_updateInterval.Value];
        }
        else
        {
            _updateVisitor.LowPowerMode = !overlayActive;
            if (fanControlActive || overlayActive)
            {
                timer.Interval = 1000;
            }
            else
            {
                bool hasTraySensors = _systemTray != null && _systemTray.HasSensors;
                timer.Interval = hasTraySensors ? 3000 : 5000;
            }
        }

        ApplySmartCycle();
    }

    // The choice counts readings with the window open. In the tray the drives are already read only once a minute, so the
    // same choice takes fewer of them to wait about the same time.
    private void ApplySmartCycle()
    {
        if (_smartUpdateCycle == null)
            return;

        long cycles = SmartCycles[_smartUpdateCycle.Value];
        if (_updateVisitor.LowPowerMode)
            cycles = Math.Max(1, cycles * UpdateMilliseconds[_updateInterval.Value] / UpdateVisitor.LowPowerDriveMilliseconds);

        StorageDevice.SmartUpdateCycleCount = (uint)cycles;
    }

    // The library keeps 24 hours of values per sensor unless told otherwise; only the plot needs them.
    private TimeSpan SensorHistoryWindow => _showPlot != null && _showPlot.Value ? TimeSpan.FromSeconds(GraphSeconds[_graphPeriod.Value]) : TimeSpan.Zero;

    // Sensors that show up after the start (memory modules, GPU hot spot).
    private void TrackNewSensor(ISensor sensor) => sensor.ValuesTimeWindow = SensorHistoryWindow;

    public void SyncSensorHistoryTracking()
    {
        TimeSpan timeWindow = SensorHistoryWindow;
        _computer.Accept(new SensorVisitor(sensor => sensor.ValuesTimeWindow = timeWindow));
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        ApplyAdaptivePolling();
        if (WindowState == FormWindowState.Minimized)
        {
            TryTrimWorkingSetOnce();
        }
        else if (WindowState == FormWindowState.Normal || WindowState == FormWindowState.Maximized)
        {
            ResetWorkingSetTrimmed();
        }
    }

    public void TryTrimWorkingSetOnce()
    {
        if (!_isWorkingSetTrimmed)
        {
            _isWorkingSetTrimmed = true;
            TrimWorkingSet();
        }
    }

    public void ResetWorkingSetTrimmed()
    {
        _isWorkingSetTrimmed = false;
    }

    // The headers are translated, the names of the settings are not.
    private static string ColumnWidthKey(int index) => $"treeView.Columns.{SavedColumns[index]}.Width";

    private void SaveConfiguration()
    {
        if (_plotPanel == null || _settings == null)
            return;

        _plotPanel.SetCurrentSettings();

        for (int i = 0; i < treeView.Columns.Count; i++)
            _settings.SetValue(ColumnWidthKey(i), treeView.Columns[i].Width);

        string fileName = AppInfo.ConfigFile;

        try
        {
            _settings.Save(fileName);
        }
        catch (UnauthorizedAccessException)
        {
            MessageBox.Show(L($"Sem permissão para escrever em '{fileName}'. As definições não foram guardadas."),
                            L("Erro"),
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error);
        }
        catch (IOException)
        {
            MessageBox.Show(L($"Não é possível escrever em '{fileName}'. As definições não foram guardadas."),
                            L("Erro"),
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error);
        }
    }

    private void MainForm_Load(object sender, EventArgs e)
    {
        Rectangle newBounds = new()
        {
            X = _settings.GetValue("mainForm.Location.X", Location.X),
            Y = _settings.GetValue("mainForm.Location.Y", Location.Y),
            Width = _settings.GetValue("mainForm.Width", 1100),
            Height = _settings.GetValue("mainForm.Height", 720)
        };

        Rectangle fullWorkingArea = new(int.MaxValue, int.MaxValue, int.MinValue, int.MinValue);

        foreach (Screen screen in Screen.AllScreens)
            fullWorkingArea = Rectangle.Union(fullWorkingArea, screen.Bounds);

        Rectangle intersection = Rectangle.Intersect(fullWorkingArea, newBounds);
        if (intersection.Width < 20 || intersection.Height < 20 || !_settings.Contains("mainForm.Location.X"))
        {
            newBounds.X = (Screen.PrimaryScreen.WorkingArea.Width / 2) - (newBounds.Width / 2);
            newBounds.Y = (Screen.PrimaryScreen.WorkingArea.Height / 2) - (newBounds.Height / 2);
        }

        Bounds = newBounds;

        RestoreCollapsedNodeState(treeView);

        FormClosed += MainForm_FormClosed;
    }

    private void RestoreCollapsedNodeState(TreeViewAdv treeViewAdv)
    {
        var collapsedHwNodes = treeViewAdv.AllNodes
                                          .Where(n => n.IsExpanded && n.Tag is IExpandPersistNode expandPersistNode && !expandPersistNode.Expanded)
                                          .OrderByDescending(n => n.Level)
                                          .ToList();

        foreach (TreeNodeAdv node in collapsedHwNodes)
        {
            node.IsExpanded = false;
        }
    }
}
