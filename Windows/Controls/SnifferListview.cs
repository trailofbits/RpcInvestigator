//
// Copyright (c) 2022-present, Trail of Bits, Inc.
// All rights reserved.
//
// This source code is licensed in accordance with the terms specified in
// the LICENSE file found in the root directory of this source tree.
//
using RpcInvestigator.Util;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace RpcInvestigator.Windows.Controls
{
    internal sealed class SnifferListview : DataGridView
    {
        private readonly SnifferCallbackTable callbacks;
        private readonly Settings settings;
        private readonly EventRows data = new();
        private List<string> chosenColumns;

        public SnifferListview(SnifferCallbackTable callbacks, Settings settings)
        {
            this.callbacks = callbacks;
            this.settings = settings;
            Name = "snifferListview";
            Dock = DockStyle.Fill;
            Visible = false;
            DoubleBuffered = true;
            ReadOnly = true;
            VirtualMode = true;
            AllowUserToAddRows = false;
            AllowUserToDeleteRows = false;
            AllowUserToOrderColumns = true;
            RowHeadersVisible = false;
            SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            BackgroundColor = SystemColors.Window;
            AlternatingRowsDefaultCellStyle.BackColor = Color.LightBlue;

            chosenColumns = settings.m_SnifferColumns.Count == 0
                ? new List<string>
                {
                    "Timestamp", "ProcessId", "ThreadId", "UserSid", "Task", "Opcode",
                    "InterfaceUuid", "ProcNum", "Protocol", "NetworkAddress", "Endpoint",
                    "Params", "AuthenticationLevel", "ImpersonationLevel"
                }
                : settings.m_SnifferColumns;
            BuildColumns();
        }

        public void ChooseColumns(Guid provider)
        {
            var available = EventRows.FieldNames.ToList();
            try
            {
                var info = EtwProviderParser.GetDistinctProviderEventInfo(provider);
                if (info.TryGetValue("UserDataProperties", out var names))
                {
                    available.AddRange(names);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Unable to load columns: " + ex.Message);
                return;
            }

            using var chooser = new EtwColumnPicker(available.Distinct().ToList(), chosenColumns, settings);
            if (chooser.ShowDialog() == DialogResult.OK)
            {
                chosenColumns = chooser.m_SelectedColumns;
                BuildColumns();
            }
        }

        private void BuildColumns()
        {
            var names = chosenColumns.SelectMany(name => name == "Params"
                ? new[] { "Params-0", "Params-1", "Params-2", "Params-3" }
                : new[] { name }).Distinct().ToList();
            Rebuild(() =>
            {
                Columns.Clear();
                data.SetColumns(names);
                foreach (var name in names)
                {
                    Columns.Add(new DataGridViewTextBoxColumn
                    {
                        Name = name,
                        Width = name switch
                        {
                            "Timestamp" => 170,
                            "ActivityId" or "InterfaceUuid" => 255,
                            _ => Math.Max(105, TextRenderer.MeasureText(name, Font).Width + 35)
                        },
                        ToolTipText = "Click to sort. Right-click to filter.",
                        SortMode = DataGridViewColumnSortMode.Programmatic
                    });
                }
            });
        }

        public void SetGroupingStrategy(bool enabled) =>
            Rebuild(() => data.GroupByActivity(enabled));

        public void Append(List<ParsedEtwEvent> batch)
        {
            if (batch.Count == 0)
            {
                return;
            }

            if (data.Rows == data.Events)
            {
                data.Add(batch);
                RowCount = data.Rows.Count;
            }
            else
            {
                Rebuild(() => data.Add(batch));
            }
        }

        public void Reset()
        {
            RowCount = 0;
            data.Clear();
        }

        // Preserve selection by model identity, not the row number in an old view.
        private void Rebuild(Action change)
        {
            var selection = SelectedRows.Cast<DataGridViewRow>()
                .Select(row => data.Rows[row.Index]).Where(item => item != null).ToHashSet();
            int top = FirstDisplayedScrollingRowIndex;
            int left = HorizontalScrollingOffset;
            RowCount = 0;
            change();
            foreach (DataGridViewColumn column in Columns)
            {
                column.HeaderText = column.Name + (data.FilterFor(column.Name) == "" ? "" : " *");
                column.HeaderCell.SortGlyphDirection = column.Name != data.SortColumn
                    ? SortOrder.None
                    : data.Descending ? SortOrder.Descending : SortOrder.Ascending;
            }
            RowCount = data.Rows.Count;
            ClearSelection();
            for (int i = 0; selection.Count > 0 && i < RowCount; i++)
            {
                if (selection.Remove(data.Rows[i]))
                {
                    Rows[i].Selected = true;
                }
            }
            if (top > 0 && top < RowCount)
            {
                FirstDisplayedScrollingRowIndex = top;
            }
            HorizontalScrollingOffset = left;
        }

        protected override void OnCellValueNeeded(DataGridViewCellValueEventArgs e)
        {
            if (data.IsHeading(e.RowIndex))
            {
                e.Value = e.ColumnIndex == 0 ? data.Heading(e.RowIndex) : "";
            }
            else
            {
                e.Value = EventRows.Text(data.Rows[e.RowIndex], Columns[e.ColumnIndex].Name);
            }
            base.OnCellValueNeeded(e);
        }

        protected override void OnRowPrePaint(DataGridViewRowPrePaintEventArgs e)
        {
            if (!data.IsHeading(e.RowIndex))
            {
                base.OnRowPrePaint(e);
                return;
            }
            e.Handled = true;
            e.Graphics.FillRectangle(SystemBrushes.Control, e.RowBounds);
            var bounds = e.RowBounds;
            bounds.X = 6;
            TextRenderer.DrawText(e.Graphics, data.Heading(e.RowIndex), Font, bounds,
                SystemColors.ControlText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }

        protected override void OnColumnHeaderMouseClick(DataGridViewCellMouseEventArgs e)
        {
            base.OnColumnHeaderMouseClick(e);
            string column = Columns[e.ColumnIndex].Name;
            if (e.Button == MouseButtons.Left)
            {
                Rebuild(() => data.SortBy(column));
            }
            else if (e.Button == MouseButtons.Right)
            {
                ShowFilter(column);
            }
        }

        private void ShowFilter(string column)
        {
            var menu = new ContextMenuStrip();
            var input = new ToolStripTextBox { Text = data.FilterFor(column) };
            menu.Items.Add("Filter " + column).Enabled = false;
            menu.Items.Add(input);
            void Apply(string text)
            {
                menu.Close();
                Rebuild(() => data.FilterBy(column, text));
            }
            input.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    Apply(input.Text);
                }
            };
            menu.Items.Add("Apply", null, (_, _) => Apply(input.Text));
            menu.Items.Add("Clear filter", null, (_, _) => Apply(""));
            menu.Closed += (_, _) => menu.Dispose();
            menu.Show(Cursor.Position);
            input.Focus();
        }

        protected override void OnCellMouseClick(DataGridViewCellMouseEventArgs e)
        {
            base.OnCellMouseClick(e);
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
            {
                return;
            }
            if (data.IsHeading(e.RowIndex))
            {
                if (e.Button == MouseButtons.Left)
                {
                    Rebuild(() => data.ToggleGroup(e.RowIndex));
                }
                return;
            }
            if (e.Button != MouseButtons.Right)
            {
                return;
            }

            if (!Rows[e.RowIndex].Selected)
            {
                ClearSelection();
                Rows[e.RowIndex].Selected = true;
            }
            var item = data.Rows[e.RowIndex];
            var menu = new ContextMenuStrip();
            TabPages.ContextMenu.AddCopyItems(menu, this, e.ColumnIndex, index => !data.IsHeading(index));
            menu.Items.Add("Open in Library", null, (_, _) => OpenInLibrary(item));
            menu.Closed += (_, _) => menu.Dispose();
            menu.Show(Cursor.Position);
        }

        private void OpenInLibrary(ParsedEtwEvent item)
        {
            var id = item.UserDataProperties?.GetValueOrDefault("InterfaceUuid");
            if (string.IsNullOrEmpty(id))
            {
                MessageBox.Show("Unable to show RPC server details because " +
                    "there is no interface UUID present in the ETW event.");
                return;
            }
            callbacks.ShowRpcServerDetailsCallback(id.Trim('{', '}'));
        }

        public void SaveAsText()
        {
            if (data.Events.Count == 0)
            {
                return;
            }
            var location = Path.GetRandomFileName() + ".txt";
            File.WriteAllLines(location, data.Events.Select(item => item.ToString()));
            Process.Start(new ProcessStartInfo(location) { UseShellExecute = true });
        }
    }
}
