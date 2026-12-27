// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// Partial Copyright (C) Michael Möller <mmoeller@openhardwaremonitor.org> and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Aga.Controls.Tree;
using Aga.Controls.Tree.NodeControls;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Hardware.Storage;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities;

namespace LibreHardwareMonitor.Windows.Forms.UI;

public sealed partial class MainForm
{
    private void NodeTextBoxText_DrawText(object sender, DrawEventArgs e)
    {
        ApplyTreeTextStyle(sender, e);

        if (e.Node.Tag is Node node)
        {
            if (node.IsVisible)
            {
                if (_showPlot is { Value: true } && node is SensorNode sensorNode && _sensorPlotColors.TryGetValue(sensorNode.Sensor, out Color color))
                    e.TextColor = color;
            }
            else
                e.TextColor = Color.DarkGray;
        }
    }

    private void NodeTextBoxText_EditorShowing(object sender, CancelEventArgs e)
    {
        e.Cancel = !(treeView.CurrentNode != null && (treeView.CurrentNode.Tag is SensorNode || treeView.CurrentNode.Tag is HardwareNode));
    }

    private void NodeCheckBox_IsVisibleValueNeeded(object sender, NodeControlValueEventArgs e)
    {
        e.Value = e.Node.Tag is SensorNode && _showPlot is { Value: true };
    }

    private void TreeView_Click(object sender, EventArgs e)
    {
        if (!(e is MouseEventArgs m) || (m.Button != MouseButtons.Left && m.Button != MouseButtons.Right))
            return;

        NodeControlInfo info = treeView.GetNodeControlInfoAt(new Point(m.X, m.Y));
        if (m.Button == MouseButtons.Left && info.Node != null)
        {
            if (info.Node.Tag is IExpandPersistNode expandPersistNode)
            {
                expandPersistNode.Expanded = info.Node.IsExpanded;
            }
            return;
        }

        treeView.SelectedNode = info.Node;
        if (info.Node != null)
        {
            if (info.Node.Tag is SensorNode node && node.Sensor != null)
            {
                treeContextMenu.Items.Clear();
                if (node.Sensor.Parameters.Count > 0)
                {
                    ToolStripItem item = new ToolStripMenuItem(L("Parâmetros..."));
                    item.Click += delegate { ShowParameterForm(node.Sensor); };
                    treeContextMenu.Items.Add(item);
                }

                if (nodeTextBoxText.EditEnabled)
                {
                    ToolStripItem item = new ToolStripMenuItem(L("Mudar o nome"));
                    item.Click += delegate { nodeTextBoxText.BeginEdit(); };
                    treeContextMenu.Items.Add(item);
                }

                if (node.IsVisible)
                {
                    ToolStripItem item = new ToolStripMenuItem(L("Ocultar"));
                    item.Click += delegate { node.IsVisible = false; };
                    treeContextMenu.Items.Add(item);
                }
                else
                {
                    ToolStripItem item = new ToolStripMenuItem(L("Mostrar"));
                    item.Click += delegate { node.IsVisible = true; };
                    treeContextMenu.Items.Add(item);
                }

                treeContextMenu.Items.Add(new ToolStripSeparator());
                {
                    ToolStripItem item = new ToolStripMenuItem(L("Cor da linha..."));
                    item.Click += delegate
                    {
                        using ColorDialog dialog = new() { Color = node.PenColor.GetValueOrDefault() };
                        if (dialog.ShowDialog() == DialogResult.OK)
                            node.PenColor = dialog.Color;
                    };

                    treeContextMenu.Items.Add(item);
                }

                {
                    ToolStripItem item = new ToolStripMenuItem(L("Repor a cor da linha"));
                    item.Click += delegate { node.PenColor = null; };
                    treeContextMenu.Items.Add(item);
                }

                treeContextMenu.Items.Add(new ToolStripSeparator());
                {
                    ToolStripMenuItem item = new(L("Mostrar na bandeja")) { Checked = _systemTray.Contains(node.Sensor) };
                    item.Click += delegate
                    {
                        if (item.Checked)
                            _systemTray.Remove(node.Sensor);
                        else
                            _systemTray.Add(node.Sensor, true);
                    };

                    treeContextMenu.Items.Add(item);
                }

                if (_overlayConfig != null)
                {
                    string sensorId = node.Sensor.Identifier.ToString();
                    ToolStripMenuItem overlayItem = new(L("Mostrar no Overlay")) { Checked = _overlayConfig.HasCustomSensor(sensorId) };
                    overlayItem.Click += delegate { ToggleOverlaySensor(node.Sensor); };
                    treeContextMenu.Items.Add(overlayItem);
                }

                if (node.Sensor.Control != null)
                {
                    treeContextMenu.Items.Add(new ToolStripSeparator());
                    IControl control = node.Sensor.Control;

                    // A channel driven by the Fan Control page must not be fought over from here.
                    if (FanControl.FanControlEngine.IsControlManaged(control))
                    {
                        treeContextMenu.Items.Add(new ToolStripMenuItem(L("Controlado na página Ventoinhas")) { Enabled = false });
                        treeContextMenu.Show(treeView, new Point(m.X, m.Y));
                        return;
                    }

                    ToolStripMenuItem controlItem = new(L("Controlo"));
                    ToolStripItem defaultItem = new ToolStripMenuItem(L("Automático")) { Checked = control.ControlMode == ControlMode.Default };
                    controlItem.DropDownItems.Add(defaultItem);
                    defaultItem.Click += delegate { control.SetDefault(); };
                    ToolStripMenuItem manualItem = new("Manual");
                    controlItem.DropDownItems.Add(manualItem);
                    manualItem.Checked = control.ControlMode == ControlMode.Software;
                    for (int i = 0; i <= 100; i += 5)
                    {
                        if (i <= control.MaxSoftwareValue &&
                            i >= control.MinSoftwareValue)
                        {
                            ToolStripMenuItem item = new ToolStripRadioButtonMenuItem(i + " %");
                            manualItem.DropDownItems.Add(item);
                            item.Checked = control.ControlMode == ControlMode.Software && Math.Round(control.SoftwareValue) == i;
                            int softwareValue = i;
                            item.Click += delegate { control.SetSoftware(softwareValue); };
                        }
                    }

                    treeContextMenu.Items.Add(controlItem);
                }

                treeContextMenu.Show(treeView, new Point(m.X, m.Y));
            }

            if (info.Node.Tag is HardwareNode hardwareNode && hardwareNode.Hardware != null)
            {
                treeContextMenu.Items.Clear();

                if (nodeTextBoxText.EditEnabled)
                {
                    ToolStripItem item = new ToolStripMenuItem(L("Mudar o nome"));
                    item.Click += delegate { nodeTextBoxText.BeginEdit(); };
                    treeContextMenu.Items.Add(item);
                }

                treeContextMenu.Show(treeView, new Point(m.X, m.Y));
            }
        }
    }

    private void ShowParameterForm(ISensor sensorForm)
    {
        using ParameterForm form = new() { Parameters = sensorForm.Parameters, captionLabel = { Text = sensorForm.Name } };
        form.ShowDialog();
    }

    private void TreeView_NodeMouseDoubleClick(object sender, TreeNodeAdvMouseEventArgs e)
    {
        if (e.Node.Tag is SensorNode node && node.Sensor != null && node.Sensor.Parameters.Count > 0)
            ShowParameterForm(node.Sensor);
    }

    // What the "Opções da lista" button of the page offers.
    private void InitializeListOptions(TreeModel model)
    {
        UserOption hidden = new("hiddenMenuItem", false, null, _settings);
        hidden.Changed += delegate { model.ForceVisible = hidden.Value; };

        OptionsMenu menu = new(_listOptions);
        menu.AddAction(L("Repor mínimos e máximos"), ResetMinMax);
        menu.AddAction(L("Expandir tudo"), () => ExpandAll(true));
        menu.AddAction(L("Recolher tudo"), () => ExpandAll(false));
        menu.AddLine();
        menu.AddSwitch(L("Mostrar sensores ocultos"), hidden);
        ToolStripMenuItem columns = menu.AddSubmenu(L("Colunas"));
        AddColumn(L("Valor"), "valueMenuItem", 1, true);
        AddColumn(L("Mínimo"), "minMenuItem", 2, false);
        AddColumn(L("Máximo"), "maxMenuItem", 3, true);
        menu.AddLine();
        menu.AddSwitch(L("Mostrar gráfico"), _showPlot);
        menu.AddChoices(L("Posição do gráfico"), _plotLocation);
        menu.AddChoices(L("Período guardado no gráfico"), _graphPeriod);
        menu.AddAction(L("Repor gráfico"), ClearGraph);

        void AddColumn(string text, string setting, int index, bool shown)
        {
            UserOption option = new(setting, shown, null, _settings);
            option.Changed += delegate { treeView.Columns[index].IsVisible = option.Value; };
            menu.AddSwitch(text, option, columns);
        }
    }

    private void ResetMinMax() => _computer.Accept(new SensorVisitor(sensor =>
    {
        sensor.ResetMin();
        sensor.ResetMax();
    }));

    private void ExpandAll(bool expanded)
    {
        if (expanded)
            treeView.ExpandAll();
        else
            treeView.CollapseAll();

        foreach (TreeNodeAdv node in treeView.AllNodes)
        {
            if (node.Tag is IExpandPersistNode persist)
                persist.Expanded = expanded;
        }
    }

    private void TreeView_MouseMove(object sender, MouseEventArgs e)
    {
        _selectionDragging &= (e.Button & (MouseButtons.Left | MouseButtons.Right)) > 0;
        if (_selectionDragging)
            treeView.SelectedNode = treeView.GetNodeAt(e.Location);
    }

    private void TreeView_MouseDown(object sender, MouseEventArgs e)
    {
        _selectionDragging = true;
    }

    private void TreeView_MouseUp(object sender, MouseEventArgs e)
    {
        _selectionDragging = false;
    }

    private void TreeView_SizeChanged(object sender, EventArgs e)
    {
        int newWidth = treeView.Width;
        for (int i = 1; i < treeView.Columns.Count; i++)
        {
            if (treeView.Columns[i].IsVisible)
                newWidth -= treeView.Columns[i].Width;
        }

        // While the layout is being built the tree is transiently tiny; resizing the first
        // column then would cascade into shrinking the value columns to their minimum.
        if (newWidth < LogicalToDeviceUnits(80))
            return;

        treeView.Columns[0].Width = newWidth;
    }

    private void TreeView_KeyDown(object sender, KeyEventArgs e)
    {
        if (treeView.SelectedNode != null)
        {
            switch (e.KeyCode)
            {
                case Keys.Right:
                    if (treeView.SelectedNode.Tag is IExpandPersistNode expandPersistNodeR)
                    {
                        expandPersistNodeR.Expanded = true;
                    }
                    return;
                case Keys.Left:
                    if (treeView.SelectedNode.Tag is IExpandPersistNode expandPersistNodeL)
                    {
                        expandPersistNodeL.Expanded = false;
                    }
                    return;
            }
        }
    }

    private void TreeView_ColumnWidthChanged(TreeColumn column)
    {
        int index = treeView.Columns.IndexOf(column);
        int columnsWidth = 0;
        foreach (TreeColumn treeColumn in treeView.Columns)
        {
            if (treeColumn.IsVisible)
                columnsWidth += treeColumn.Width;
        }

        int nextColumnIndex = index + 1;
        while (nextColumnIndex < treeView.Columns.Count && treeView.Columns[nextColumnIndex].IsVisible == false)
            nextColumnIndex++;

        if (nextColumnIndex < treeView.Columns.Count) {
            int diff = treeView.Width - columnsWidth;
            treeView.Columns[nextColumnIndex].Width = Math.Max(20, treeView.Columns[nextColumnIndex].Width + diff);
        }
    }

}
