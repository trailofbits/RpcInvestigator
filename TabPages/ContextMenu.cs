// Copyright (c) 2022-present, Trail of Bits, Inc.
// All rights reserved.
//
// This source code is licensed in accordance with the terms specified in
// the LICENSE file found in the root directory of this source tree.
//
using System;
using System.Linq;
using System.Windows.Forms;

namespace RpcInvestigator.TabPages
{
    internal static class ContextMenu
    {
        internal static void AddCopyItems(ContextMenuStrip menu, DataGridView grid, int columnIndex,
            Func<int, bool> includeRow = null)
        {
            void Copy(int? column)
            {
                var text = CopyText(grid, column, includeRow);
                if (text.Length > 0)
                {
                    Clipboard.SetText(text);
                }
            }
            menu.Items.Add("Copy Row(s)", null, (_, _) => Copy(null));
            menu.Items.Add("Copy Column", null, (_, _) => Copy(columnIndex));
        }

        internal static string CopyText(DataGridView grid, int? columnIndex, Func<int, bool> includeRow = null)
        {
            var columns = grid.Columns.Cast<DataGridViewColumn>()
                .Where(c => c.Visible && (columnIndex == null || c.Index == columnIndex))
                .OrderBy(c => c.DisplayIndex)
                .ToArray();
            var lines = grid.SelectedRows.Cast<DataGridViewRow>()
                .Where(row => includeRow == null || includeRow(row.Index))
                .OrderBy(row => row.Index)
                .Select(row => string.Join(",", columns.Select(c => row.Cells[c.Index].FormattedValue)));
            return string.Join(Environment.NewLine, lines);
        }
    }
}
