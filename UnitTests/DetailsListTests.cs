// Copyright (c) 2022-present, Trail of Bits, Inc.
// All rights reserved.
//
// This source code is licensed in accordance with the terms specified in
// the LICENSE file found in the root directory of this source tree.
//
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RpcInvestigator;
using RpcInvestigator.Windows;
using RpcInvestigator.Windows.Controls;
using System.Linq;
using System.Windows.Forms;
using GridMenu = RpcInvestigator.TabPages.ContextMenu;

namespace UnitTests
{
    [TestClass]
    public class DetailsListTests
    {
        private record Sample(string Name, int Number, string Hidden);

        [TestMethod]
        public void EditorAndGraphAreHostedByTheApplicationForms()
        {
            UiTest.Run(() =>
            {
                using var client = new Client(null, null);
                Assert.IsInstanceOfType(client.Controls.Find("rpcClientSourceCode", true).Single(),
                    typeof(SourceEditor));

                var settings = new Settings();
                using var window = new Sniffer(null, new SnifferCallbackTable(), ref settings);
                var panel = window.Controls.Find("graphPanel", true).Single();
                Assert.IsInstanceOfType(panel.Controls[0], typeof(ActivityGraph));
                Assert.IsInstanceOfType(window.Controls.Find("snifferListview", true).Single(),
                    typeof(SnifferListview));
            });
        }

        [TestMethod]
        public void AllListViewsCreateColumnsWithoutLoadingData()
        {
            UiTest.Run(() =>
            {
                using var alpc = new RpcAlpcServerList(null);
                using var servers = new RpcServerList(null);
                using var endpoints = new RpcEndpointList(null, null);
                using var procedures = new RpcProcedureList();
                using var library = new RpcLibraryServerList(null, null);
                using var entries = new RpcLibraryProcedureList(null);
                using var services = new Services(null);
                using var descriptor = new SecurityDescriptorView();

                foreach (var tab in new TabPage[] { alpc, servers, endpoints, procedures, library, entries })
                {
                    var grid = tab.Controls.OfType<DataGridView>().Single();
                    Assert.IsTrue(grid.Columns.GetColumnCount(DataGridViewElementStates.Visible) > 0);
                    Assert.IsTrue(grid.VirtualMode);
                    Assert.IsTrue(grid.ReadOnly);
                }
                Assert.AreEqual(1, services.Controls.Find("selectedServicesListview", true).Length);
                Assert.AreEqual(1, descriptor.Controls.Find("entries", true).Length);
            });
        }

        [TestMethod]
        public void SortAndSearchPreserveModels()
        {
            UiTest.Run(() =>
            {
                var first = new Sample("Alpha", 10, "Beta");
                var second = new Sample("Beta", 2, "Alpha");
                using var grid = new DetailsList<Sample>("samples", nameof(Sample.Hidden));
                grid.SetRows(new[] { first, second });
                Assert.IsTrue(grid.SelectModel(item => item == first));
                var number = grid.Columns[nameof(Sample.Number)];
                grid.SortBy(number);
                Assert.AreEqual(2, grid[number.Index, 0].Value);
                Assert.AreSame(first, grid.SelectedModels.Single());
                grid.SortBy(number);
                Assert.AreEqual(10, grid[number.Index, 0].Value);
                grid.Search("bEtA");
                Assert.AreEqual(1, grid.RowCount);
                Assert.AreEqual("Beta", grid[nameof(Sample.Name), 0].Value);
                Assert.IsFalse(grid.SelectModel(item => item.Name == "Missing"));
                Assert.AreEqual(1, grid.RowCount);
                Assert.IsTrue(grid.SelectModel(item => item == first));
                Assert.AreSame(first, grid.SelectedModels.Single());
                Assert.AreEqual(2, grid.RowCount);
                grid.Search("absent");
                Assert.AreEqual(0, grid.RowCount);
                grid.Search("");
                Assert.AreEqual(2, grid.RowCount);
                grid.SetRows(System.Array.Empty<Sample>());
                Assert.AreEqual(0, grid.RowCount);
            });
        }

        [TestMethod]
        public void CopyUsesDisplayedValuesAndIgnoresHiddenColumnsAndGroupRows()
        {
            UiTest.Run(() =>
            {
                using var grid = new DetailsList<Sample>("samples", nameof(Sample.Hidden));
                grid.SetValue(nameof(Sample.Number), item => $"0x{item.Number:X}");
                grid.SetRows(new[] { new Sample("Alpha", 10, "Hidden"), new Sample("Beta", 2, "Hidden") });
                var number = grid.Columns[nameof(Sample.Number)];
                number.DisplayIndex = 0;
                grid.SelectAll();
                Assert.AreEqual("0xA,Alpha\r\n0x2,Beta", GridMenu.CopyText(grid, null));
                Assert.AreEqual("0xA\r\n0x2", GridMenu.CopyText(grid, number.Index));
                Assert.AreEqual("0x2,Beta", GridMenu.CopyText(grid, null, index => index != 0));
                grid.ClearSelection();
                Assert.AreEqual("", GridMenu.CopyText(grid, null));
            });
        }
    }
}
