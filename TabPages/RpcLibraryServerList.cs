//
// Copyright (c) 2022-present, Trail of Bits, Inc.
// All rights reserved.
//
// This source code is licensed in accordance with the terms specified in
// the LICENSE file found in the root directory of this source tree.
//
using RpcInvestigator.Windows.Controls;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
using NtApiDotNet.Win32;
using NtApiDotNet;
using System.Diagnostics;
using System.Linq;
using RpcInvestigator.TabPages;

namespace RpcInvestigator
{
    using static TraceLogger;

    public class RpcLibraryServerList : TabPage
    {
        private readonly DetailsList<RpcServer> m_Listview;
        private RpcLibrary m_Library;
        private TabManager m_Manager;

        public RpcLibraryServerList(RpcLibrary Library, TabManager Manager)
        {
            m_Manager = Manager;
            m_Library = Library;
            m_Listview = new DetailsList<RpcServer>("RpcLibraryServersListview",
                nameof(RpcServer.TransferSyntaxId), nameof(RpcServer.TransferSyntaxVersion),
                nameof(RpcServer.Offset), nameof(RpcServer.Client));
            m_Listview.Columns.Remove(nameof(RpcServer.Procedures));
            m_Listview.Columns.Remove(nameof(RpcServer.Server));
            m_Listview.Columns.Remove(nameof(RpcServer.ComplexTypes));
            m_Listview.Columns.Remove(nameof(RpcServer.Endpoints));
            m_Listview.RowActivated += row =>
                m_Manager.LoadRpcEndpointsTab(row.Name, row.Endpoints.ToList(), row.Name);
            m_Listview.AddAction("New Client", ContextMenuNewClient);
            m_Listview.AddAction("View Procedures", server => _ = m_Manager.LoadRpcLibraryProceduresTab(server));
            m_Listview.EnableSearch();
            Controls.Add(m_Listview);
        }

        public void ScrollToServer(Guid InterfaceId)
        {
            if (m_Listview.SelectModel(server => server.InterfaceId.Equals(InterfaceId)))
            {
                return;
            }
            MessageBox.Show("RPC server " + InterfaceId.ToString() + " doesn't exist " +
                "in the library.");
        }

        public async Task<bool> Build(
            RpcLibraryFilter Filter,
            ToolStripProgressBar ProgressBar,
            ToolStripStatusLabel ProgressLabel
            )
        {
            Text = "Servers";
            Name = "Servers";
            ImageIndex = 3;
            try
            {
                using (NtToken token = NtProcess.Current.OpenToken())
                {
                    ProgressBar.Step = 1;
                    ProgressBar.Value = 0;
                    ProgressBar.Visible = true;
                    var results = new List<RpcServer>();
                    await Task.Run(() =>
                    {
                        results = m_Library.Find(Filter);
                    });
                    if (results.Count > 0)
                    {
                        m_Listview.SetRows(results);
                    }
                    ProgressBar.Value = 0;
                    ProgressBar.Visible = false;
                }
            }
            catch (Exception ex)
            {
                Trace(TraceLoggerType.RpcLibraryServerList,
                    TraceEventType.Error,
                    "Unable to retrieve RPC library server list: " + ex.Message);
            }
            return true;
        }

        public int GetCount() => m_Listview.Models.Count;

        private void ContextMenuNewClient(RpcServer server)
        {
            var id = server.InterfaceId;
            var version = server.InterfaceVersion;
            var match = m_Library.Get(id, version);
            if (match == null)
            {
                MessageBox.Show("Unable to locate RPC server in library with id " +
                    id.ToString() + ", version " + version.ToString());
                return;
            }
            var endpoint = RpcAlpcServerList.FindEndpoint(id, version);
            if (endpoint == null)
            {
                MessageBox.Show("Unable to locate an endpoint for RPC server id " +
                    id.ToString() + ", version " + version.ToString());
                return;
            }
            var clientWindow = new Client(server, endpoint);
            clientWindow.ShowDialog();
        }
    }
}
