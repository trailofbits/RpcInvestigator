//
// Copyright (c) 2022-present, Trail of Bits, Inc.
// All rights reserved.
//
// This source code is licensed in accordance with the terms specified in
// the LICENSE file found in the root directory of this source tree.
//
using System;
using System.Collections.Generic;
using System.Linq;
using NtApiDotNet.Win32;
using NtApiDotNet;
using System.Windows.Forms;
using RpcInvestigator.Windows;
using RpcInvestigator.Windows.Controls;
using System.Diagnostics;
using RpcInvestigator.TabPages;

namespace RpcInvestigator
{
    using static TraceLogger;

    public class RpcAlpcServerList : TabPage
    {
        private readonly DetailsList<RpcAlpcServer> m_Listview;
        private TabManager m_TabManager;

        public RpcAlpcServerList(TabManager Manager)
        {
            m_TabManager = Manager;
            m_Listview = new DetailsList<RpcAlpcServer>("RpcAlpcServerListview",
                nameof(RpcAlpcServer.SecurityDescriptor));
            m_Listview.Columns.Remove(nameof(RpcAlpcServer.Endpoints));
            m_Listview.EnableSearch();
            m_Listview.RowActivated += row =>
                m_TabManager.LoadRpcEndpointsTab(row.Name, row.Endpoints.ToList(), row.Name);
            m_Listview.AddAction("Open in Library", ContextMenuOpenAlpcServerInLibrary);
            m_Listview.AddAction("View Security Descriptor", ViewSecurityDescriptor);
            m_Listview.AddAction("View Procedures", ContextMenuViewProcedures);
            Controls.Add(m_Listview);
        }

        public int GetCount() => m_Listview.Models.Count;

        public List<RpcAlpcServer> GetAll() => m_Listview.Models.ToList();

        public void Build()
        {
            IEnumerable<RpcAlpcServer> servers;
            Text = "RPC ALPC Servers by Process";
            Name = "RPC ALPC Servers by Process";
            ImageIndex = 0;
            try
            {
                using (NtToken token = NtProcess.Current.OpenToken())
                {
                    token.SetPrivilege(TokenPrivilegeValue.SeDebugPrivilege, PrivilegeAttributes.Enabled, true);
                    servers = RpcAlpcServer.GetAlpcServers();
                    if (servers.Count() == 0)
                    {
                        Trace(TraceLoggerType.RpcAlpcServerList,
                            TraceEventType.Error,
                            "No RPC servers available.");
                    }
                    else
                    {
                        Trace(TraceLoggerType.RpcAlpcServerList,
                            TraceEventType.Information,
                            "Retrieved " + servers.Count() + " RPC ALPC servers.");
                        m_Listview.SetRows(servers);
                    }
                }
            }
            catch (Exception ex)
            {
                Trace(TraceLoggerType.RpcAlpcServerList,
                    TraceEventType.Error,
                    "Unable to retrieve RPC server list: " + ex.Message);
            }
        }

        public
        static
        RpcEndpoint
        FindEndpoint(
            Guid InterfaceId,
            Version InterfaceVersion
            )
        {
            var alpcServers = RpcAlpcServer.GetAlpcServers().ToList();
            RpcEndpoint match = null;

            if (alpcServers.Count() == 0)
            {
                Trace(TraceLoggerType.RpcAlpcServerList,
                    TraceEventType.Warning,
                    "FindEndpoint: No RPC ALPC servers available.");
                return null;
            }

            foreach (var server in alpcServers)
            {
                match = server.Endpoints.FirstOrDefault(endpoint =>
                    endpoint.InterfaceId.Equals(InterfaceId) &&
                    endpoint.InterfaceVersion.Equals(InterfaceVersion));
                if (match != null)
                {
                    break;
                }
            }

            if (match == null)
            {
                Trace(TraceLoggerType.RpcAlpcServerList,
                    TraceEventType.Warning,
                    "FindEndpoint: No ALPC server match for UUID " +
                    InterfaceId + " and version " + InterfaceVersion);
            }
            return match;
        }

        private static void ViewSecurityDescriptor(RpcAlpcServer server)
        {
            if (server.SecurityDescriptor == null)
            {
                MessageBox.Show("No security descriptor is available.");
                return;
            }
            var sdView = new SecurityDescriptorView();
            sdView.BuildSdView(server.SecurityDescriptor.ToString());
            sdView.Show();
        }

        private void ContextMenuViewProcedures(RpcAlpcServer server)
        {
            _ = m_TabManager.LoadRpcLibraryProceduresTab(new RpcLibraryFilter{
                FilterType = RpcLibraryFilterType.FilterByKeyword,
                Keyword = server.Name });
        }

        private async void ContextMenuOpenAlpcServerInLibrary(RpcAlpcServer alpcServer)
        {
            if (m_TabManager.IsLibraryEmpty())
            {
                MessageBox.Show("The library is empty. Please click the Refresh menu " +
                    "item under the Library menu to regenerate it.");
                return;
            }
            var filter = new RpcLibraryFilter
            {
                FilterType = RpcLibraryFilterType.FilterByKeyword,
                Keyword = alpcServer.Name
            };
            _ = await m_TabManager.LoadRpcLibraryServersTab(filter);
        }
    }
}
