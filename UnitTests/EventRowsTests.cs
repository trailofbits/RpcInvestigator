//
// Copyright (c) 2022-present, Trail of Bits, Inc.
// All rights reserved.
//
// This source code is licensed in accordance with the terms specified in
// the LICENSE file found in the root directory of this source tree.
//
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RpcInvestigator;
using RpcInvestigator.Util;
using RpcInvestigator.Windows;
using RpcInvestigator.Windows.Controls;
using System;
using System.Collections.Generic;
using System.Linq;

namespace UnitTests
{
    [TestClass]
    public class EventRowsTests
    {
        private static ParsedEtwEvent Sample(Guid activityId, uint id, string task) => new()
        {
            ActivityId = activityId,
            ProcessId = id,
            ThreadId = 25,
            Task = task,
            Keywords = new List<string> { "One", "Two" },
            UserDataProperties = new Dictionary<string, string>
            {
                ["ProcNum"] = "15",
                ["Params-0"] = "12",
                ["Params-1"] = "abc"
            }
        };

        [TestMethod]
        public void FieldsAndParametersKeepTheirDisplayFormats()
        {
            var row = Sample(Guid.Empty, 42, "Example");
            Assert.AreEqual("42", EventRows.Text(row, "ProcessID"));
            Assert.AreEqual("25", EventRows.Text(row, "ThreadId"));
            Assert.AreEqual("One, Two", EventRows.Text(row, "Keywords"));
            Assert.AreEqual("0xF", EventRows.Text(row, "ProcNum"));
            Assert.AreEqual("12", EventRows.Text(row, "Params-0"));
            Assert.AreEqual("abc", EventRows.Text(row, "Params-1"));
            Assert.AreEqual("", EventRows.Text(row, "Params-2"));
            row.UserDataProperties = null;
            Assert.AreEqual("", EventRows.Text(row, "ProcNum"));
            Assert.IsFalse(EventRows.FieldNames.Contains("UserDataProperties"));
        }

        [TestMethod]
        public void FilteringAndGroupingKeepArrivalOrderForExport()
        {
            var data = new EventRows();
            var id = Guid.NewGuid();
            var first = Sample(id, 20, "Example");
            var second = Sample(Guid.NewGuid(), 3, "Another");
            var third = Sample(id, 2, "EXAMPLE");
            data.Add(new() { first, second });
            Assert.AreSame(data.Events, data.Rows);
            data.SortBy("ProcessId");
            Assert.AreSame(second, data.Rows[0]);
            data.SortBy("ProcessId");
            Assert.AreSame(first, data.Rows[0]);
            data.FilterBy("Task", "example");
            data.GroupByActivity(true);
            data.ToggleGroup(0);
            data.Add(new() { third });
            Assert.AreEqual(1, data.Rows.Count);
            Assert.IsTrue(data.IsHeading(0));
            StringAssert.Contains(data.Heading(0), id.ToString());
            data.ToggleGroup(0);
            Assert.AreSame(first, data.Rows[1]);
            Assert.AreSame(third, data.Rows[2]);
            data.SetColumns(new[] { "Keywords" });
            Assert.IsTrue(data.IsHeading(3));
            Assert.AreSame(second, data.Rows[4]);
            data.GroupByActivity(false);
            CollectionAssert.AreEqual(new[] { first, second, third }, data.Rows.ToArray());
            Assert.AreSame(data.Events, data.Rows);
            data.Clear();
            Assert.AreEqual(0, data.Rows.Count);
        }

        [TestMethod]
        public void ScrolledGridKeepsPositionAndSelectionWhenEventsArrive()
        {
            UiTest.Run(() =>
            {
                var settings = new Settings { m_SnifferColumns = new() { "ProcessId" } };
                using var grid = new SnifferListview(new SnifferCallbackTable(), settings) { Visible = true };
                grid.CreateControl();
                const int count = 100000;
                var id = Guid.NewGuid();
                grid.Append(Enumerable.Range(0, count).Select(i => new ParsedEtwEvent
                {
                    ActivityId = id,
                    ProcessId = (uint)i
                }).ToList());
                grid.FirstDisplayedScrollingRowIndex = count / 2;
                grid.ClearSelection();
                grid.Rows[count / 2].Selected = true;
                grid.Append(new() { Sample(id, count, "Last") });
                Assert.AreEqual(count / 2, grid.FirstDisplayedScrollingRowIndex);
                Assert.AreEqual("100000", grid[0, count].Value);
                grid.SetGroupingStrategy(true);
                Assert.AreEqual(count + 2, grid.RowCount);
                Assert.AreEqual(count / 2, grid.FirstDisplayedScrollingRowIndex);
                Assert.AreEqual("50000", grid.SelectedRows[0].Cells[0].Value);
            });
        }

        [TestMethod]
        public void VirtualGridPreservesSelectionAcrossGroupingAndBatches()
        {
            UiTest.Run(() =>
            {
                var settings = new Settings { m_SnifferColumns = new() { "Task", "Params" } };
                using var grid = new SnifferListview(new SnifferCallbackTable(), settings);
                Assert.IsTrue(grid.VirtualMode);
                Assert.AreEqual(5, grid.Columns.Count);
                var id = Guid.NewGuid();
                grid.Append(new() { Sample(id, 10, "One"), Sample(Guid.NewGuid(), 1, "Two") });
                Assert.AreEqual("abc", grid["Params-1", 0].Value);
                grid.ClearSelection();
                grid.Rows[1].Selected = true;
                grid.SetGroupingStrategy(true);
                grid.Append(new() { Sample(id, 4, "Three") });
                Assert.AreEqual(5, grid.RowCount);
                Assert.AreEqual("Three", grid["Task", 2].Value);
                Assert.AreEqual(4, grid.SelectedRows[0].Index);
                Assert.AreEqual("Two", grid["Task", 4].Value);
                grid.SetGroupingStrategy(false);
                Assert.AreEqual(1, grid.SelectedRows[0].Index);
                grid.Reset();
                Assert.AreEqual(0, grid.RowCount);
            });
        }
    }
}
