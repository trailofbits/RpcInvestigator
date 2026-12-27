// Copyright (c) 2022-present, Trail of Bits, Inc.
// All rights reserved.
//
// This source code is licensed in accordance with the terms specified in
// the LICENSE file found in the root directory of this source tree.
//
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace RpcInvestigator.Windows.Controls
{
    // Keep the models in display order and only format cells that the grid requests.
    internal sealed class DetailsList<T> : DataGridView where T : class
    {
        private readonly ContextMenuStrip rowMenu = new();
        private readonly List<(string Label, Action<T> Run)> actions = new();
        private IReadOnlyList<T> source = Array.Empty<T>();
        private List<T> view = new();
        private string keyword = "";
        private DataGridViewColumn sortColumn;
        private bool descending;
        private bool searchable;

        internal event Action<T> RowActivated;
        internal IReadOnlyList<T> Models => source;
        internal IEnumerable<T> SelectedModels => SelectedRows.Cast<DataGridViewRow>()
            .OrderBy(row => row.Index).Select(row => view[row.Index]);

        internal DetailsList(string name, params string[] hidden)
        {
            Name = name;
            Dock = DockStyle.Fill;
            ReadOnly = true;
            VirtualMode = true;
            RowHeadersVisible = false;
            AllowUserToAddRows = false;
            AllowUserToDeleteRows = false;
            AllowUserToOrderColumns = true;
            SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText;
            AlternatingRowsDefaultCellStyle.BackColor = Color.LightBlue;
            BackgroundColor = SystemColors.Window;
            DoubleBuffered = true;

            foreach (PropertyDescriptor property in TypeDescriptor.GetProperties(typeof(T)))
            {
                if (property.IsBrowsable)
                {
                    Columns.Add(new DataGridViewTextBoxColumn
                    {
                        Name = property.Name,
                        HeaderText = property.DisplayName,
                        Visible = !hidden.Contains(property.Name),
                        SortMode = DataGridViewColumnSortMode.Programmatic,
                        Tag = new Func<T, object>(property.GetValue)
                    });
                }
            }
        }

        internal void SetValue(string column, Func<T, object> getter)
        {
            Columns[column].Tag = getter;
        }

        internal void AddAction(string label, Action<T> run)
        {
            actions.Add((label, run));
        }

        internal void EnableSearch()
        {
            searchable = true;
        }

        internal void SetRows(IEnumerable<T> items)
        {
            source = items.ToList();
            keyword = "";
            RebuildView();
            AutoResizeColumns(DataGridViewAutoSizeColumnsMode.DisplayedCells);
        }

        internal void Search(string text)
        {
            keyword = text;
            RebuildView();
        }

        internal void SortBy(DataGridViewColumn column)
        {
            descending = column == sortColumn && !descending;
            if (sortColumn != null)
            {
                sortColumn.HeaderCell.SortGlyphDirection = SortOrder.None;
            }
            sortColumn = column;
            column.HeaderCell.SortGlyphDirection = descending ? SortOrder.Descending : SortOrder.Ascending;
            RebuildView();
        }

        internal bool SelectModel(Predicate<T> match)
        {
            int index = view.FindIndex(match);
            // A link from another tab can target an item hidden by a search.
            if (index < 0 && keyword.Length > 0 && source.Any(item => match(item)))
            {
                Search("");
                index = view.FindIndex(match);
            }
            if (index < 0)
            {
                return false;
            }
            CurrentCell = this[Columns.GetFirstColumn(DataGridViewElementStates.Visible).Index, index];
            ClearSelection();
            Rows[index].Selected = true;
            return true;
        }

        private static object Value(DataGridViewColumn column, T item)
        {
            return ((Func<T, object>)column.Tag)(item);
        }

        private bool Matches(object value)
        {
            return value?.ToString()?.Contains(keyword, StringComparison.CurrentCultureIgnoreCase) == true;
        }

        private void RebuildView()
        {
            IEnumerable<T> items = source;
            if (keyword.Length > 0)
            {
                var visible = Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).ToArray();
                items = items.Where(item => visible.Any(c => Matches(Value(c, item))));
            }
            if (sortColumn != null)
            {
                object Key(T item)
                {
                    var value = Value(sortColumn, item);
                    return value is IComparable ? value : value?.ToString();
                }
                items = descending ? items.OrderByDescending(Key) : items.OrderBy(Key);
            }

            var selection = SelectedModels.ToHashSet(ReferenceEqualityComparer.Instance);
            var next = items.ToList();
            RowCount = 0;
            view = next;
            RowCount = view.Count;
            ClearSelection();
            if (selection.Count > 0)
            {
                for (int i = 0; i < view.Count; i++)
                {
                    if (selection.Contains(view[i]))
                    {
                        Rows[i].Selected = true;
                    }
                }
            }
        }

        protected override void OnCellValueNeeded(DataGridViewCellValueEventArgs e)
        {
            e.Value = Value(Columns[e.ColumnIndex], view[e.RowIndex]);
            base.OnCellValueNeeded(e);
        }

        protected override void OnCellFormatting(DataGridViewCellFormattingEventArgs e)
        {
            if (keyword.Length > 0 && Matches(e.Value))
            {
                e.CellStyle.BackColor = Color.Khaki;
                e.CellStyle.ForeColor = Color.Black;
            }
            base.OnCellFormatting(e);
        }

        protected override void OnCellDoubleClick(DataGridViewCellEventArgs e)
        {
            base.OnCellDoubleClick(e);
            if (e.RowIndex >= 0 && e.ColumnIndex >= 0)
            {
                RowActivated?.Invoke(view[e.RowIndex]);
            }
        }

        protected override void OnColumnHeaderMouseClick(DataGridViewCellMouseEventArgs e)
        {
            base.OnColumnHeaderMouseClick(e);
            if (e.Button == MouseButtons.Left)
            {
                SortBy(Columns[e.ColumnIndex]);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Right)
            {
                return;
            }

            var hit = HitTest(e.X, e.Y);
            while (rowMenu.Items.Count > 0)
            {
                rowMenu.Items[0].Dispose();
            }
            if (hit.Type == DataGridViewHitTestType.ColumnHeader)
            {
                AddColumnChoices();
            }
            else
            {
                if (hit.Type == DataGridViewHitTestType.Cell)
                {
                    if (!Rows[hit.RowIndex].Selected)
                    {
                        CurrentCell = this[hit.ColumnIndex, hit.RowIndex];
                        ClearSelection();
                        Rows[hit.RowIndex].Selected = true;
                    }
                    var item = view[hit.RowIndex];
                    TabPages.ContextMenu.AddCopyItems(rowMenu, this, hit.ColumnIndex);
                    foreach (var action in actions)
                    {
                        rowMenu.Items.Add(action.Label, null, (_, _) => action.Run(item));
                    }
                }
                // Reset remains available when a search returns no rows.
                if (searchable)
                {
                    AddSearch();
                }
            }
            if (rowMenu.Items.Count > 0)
            {
                rowMenu.Show(this, e.Location);
            }
        }

        private void AddColumnChoices()
        {
            int visible = Columns.GetColumnCount(DataGridViewElementStates.Visible);
            foreach (DataGridViewColumn column in Columns)
            {
                var choice = new ToolStripMenuItem(column.HeaderText)
                {
                    Checked = column.Visible,
                    Enabled = !column.Visible || visible > 1
                };
                choice.Click += (_, _) =>
                {
                    column.Visible = !column.Visible;
                    if (keyword.Length > 0)
                    {
                        RebuildView();
                    }
                };
                rowMenu.Items.Add(choice);
            }
        }

        private void AddSearch()
        {
            rowMenu.Items.Add("Reset", null, (_, _) => Search(""));
            var search = new ToolStripTextBox { Text = keyword };
            search.TextBox.PlaceholderText = "<keyword search>";
            search.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    rowMenu.Close();
                    Search(search.Text);
                }
            };
            rowMenu.Items.Add(search);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                rowMenu.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
