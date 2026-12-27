//
// Copyright (c) 2022-present, Trail of Bits, Inc.
// All rights reserved.
//
// This source code is licensed in accordance with the terms specified in
// the LICENSE file found in the root directory of this source tree.
//
using System;
using System.Collections.Generic;
using NtApiDotNet.Win32;
using System.Windows.Forms;
using RpcInvestigator.Windows.Controls;
using System.Diagnostics;
using System.Linq;
using NtApiDotNet;
using RpcInvestigator.TabPages;

namespace RpcInvestigator
{
    using static TraceLogger;

    public class RpcEndpointList : TabPage
    {
        private readonly DetailsList<RpcEndpoint> m_Listview;
        private RpcLibrary m_Library;
        private TabManager m_Manager;

        public RpcEndpointList (RpcLibrary Library, TabManager Manager)
        {
            m_Manager = Manager;
            m_Library = Library;
            m_Listview = new DetailsList<RpcEndpoint>("RpcEndpointListview");
            m_Listview.RowActivated += selectedRow =>
            {
                var id = selectedRow.InterfaceId;
                var version = selectedRow.InterfaceVersion;
                var server = m_Library.Get(id, version);
                if (server == null)
                {
                    MessageBox.Show("Unable to locate RPC server " +
                        id.ToString() + ", version " + version.ToString());
                    return;
                }

                m_Manager.LoadRpcProceduresTab(server.Name, server.Procedures.ToList());
            };
            m_Listview.AddAction("New Client", ContextMenuNewClient);
            Controls.Add(m_Listview);
        }

        public void Build(string Name, List<RpcEndpoint> Endpoints)
        {
            this.Name = Name;
            Text = BuildTabTitle(Name);
            ImageIndex = 1;
            try
            {
                using (NtToken token = NtProcess.Current.OpenToken())
                {
                    if (Endpoints.Count > 0)
                    {
                        m_Listview.SetRows(Endpoints);
                    }
                }
            }
            catch (Exception ex)
            {
                Trace(TraceLoggerType.RpcEndpointList,
                    TraceEventType.Error,
                    "Unable to retrieve RPC endpoint list: " + ex.Message);
            }
        }

        public int GetCount() => m_Listview.Models.Count;

        private void ContextMenuNewClient(RpcEndpoint endpoint)
        {
            var id = endpoint.InterfaceId;
            var version = endpoint.InterfaceVersion;
            var server = m_Library.Get(id, version);
            if (server == null)
            {
                MessageBox.Show("Unable to locate an RPC server definition for id " +
                    id.ToString() + ", version " + version.ToString());
                return;
            }
            var clientWindow = new Client(server, endpoint);
            clientWindow.ShowDialog();
        }

        private static string BuildTabTitle(string Name)
        {
            var name = Name;
            if (name.Length > 30)
            {
                name = name.Substring(0, 15) + "..." + name.Substring(
                    name.Length - 15, 15);
            }
            return "Endpoints for " + name;
        }
    }
}
