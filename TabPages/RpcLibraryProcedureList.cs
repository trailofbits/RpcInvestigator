//
// Copyright (c) 2022-present, Trail of Bits, Inc.
// All rights reserved.
//
// This source code is licensed in accordance with the terms specified in
// the LICENSE file found in the root directory of this source tree.
//
using RpcInvestigator.Windows.Controls;
using NtApiDotNet.Ndr;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
using NtApiDotNet.Win32;
using System.Diagnostics;

namespace RpcInvestigator
{
    using static TraceLogger;

    public class RpcLibraryProcedureList : TabPage
    {
        private readonly DetailsList<RpcLibraryProcedure> m_Listview;
        private RpcLibrary m_Library;

        public RpcLibraryProcedureList(RpcLibrary Library)
        {
            m_Library = Library;
            m_Listview = new DetailsList<RpcLibraryProcedure>("RpcLibraryProceduresListview");
            m_Listview.AddAction("New Client", ContextMenuNewClient);
            m_Listview.EnableSearch();
            Controls.Add(m_Listview);
        }

        public async Task<bool> Build(
            RpcLibraryFilter Filter,
            ToolStripProgressBar ProgressBar,
            ToolStripStatusLabel ProgressLabel
            )
        {
            var tabName = "Procedures";
            if (Filter.FilterType != RpcLibraryFilterType.NoFilter)
            {
                tabName += " for '" + Filter.Keyword + "'";
            }
            Text = tabName;
            Name = tabName;
            ImageIndex = 3;
            try
            {
                var searchResults = new List<RpcLibraryProcedure>();
                ProgressBar.Step = 1;
                ProgressBar.Value = 0;
                ProgressBar.Visible = true;
                await Task.Run(() =>
                {
                    var results = m_Library.Find(Filter);
                    foreach (var server in results)
                    {
                        foreach (var procedure in server.Procedures)
                        {
                            var formatter = DefaultNdrFormatter.Create(DefaultNdrFormatterFlags.RemoveComments);
                            string friendly = formatter.FormatProcedure(procedure);
                            searchResults.Add(new RpcLibraryProcedure()
                            {
                                FilePath = server.FilePath,
                                InterfaceId = server.InterfaceId,
                                InterfaceVersion = server.InterfaceVersion,
                                Name = friendly,
                            });
                        };
                    }
                });

                if (searchResults.Count > 0)
                {
                    m_Listview.SetRows(searchResults);
                }
                ProgressBar.Value = 0;
                ProgressBar.Visible = false;
            }
            catch (Exception ex)
            {
                Trace(TraceLoggerType.RpcLibraryProcedureList,
                    TraceEventType.Error,
                    "Unable to retrieve RPC library procedure list: " + ex.Message);
            }
            return true;
        }

        public bool Build(RpcServer Server)
        {
            Text = "Procedures";
            Name = "Procedures";
            ImageIndex = 3;
            var procs = new List<RpcLibraryProcedure>();
            try
            {
                foreach (var procedure in Server.Procedures)
                {
                    var formatter = DefaultNdrFormatter.Create(DefaultNdrFormatterFlags.RemoveComments);
                    string friendly = formatter.FormatProcedure(procedure);
                    procs.Add(new RpcLibraryProcedure()
                    {
                        FilePath = Server.FilePath,
                        InterfaceId = Server.InterfaceId,
                        InterfaceVersion = Server.InterfaceVersion,
                        Name = friendly,
                    });
                }
            }
            catch (Exception ex)
            {
                Trace(TraceLoggerType.RpcLibraryProcedureList,
                    TraceEventType.Error,
                    "Unable to retrieve RPC library procedure list: " + ex.Message);
            }
            if (procs.Count > 0)
            {
                m_Listview.SetRows(procs);
            }
            return true;
        }

        public int GetCount() => m_Listview.Models.Count;

        private void ContextMenuNewClient(RpcLibraryProcedure procedure)
        {
            var id = procedure.InterfaceId;
            var version = procedure.InterfaceVersion;
            var server = m_Library.Get(id, version);
            if (server == null)
            {
                MessageBox.Show("Unable to locate RPC server in library with UUID " + id +
                    " and version " + version);
                return;
            }
            var endpoint = RpcAlpcServerList.FindEndpoint(id, version);
            if (endpoint == null)
            {
                MessageBox.Show("Unable to locate an endpoint for RPC server UUID " +
                    id + " and version " + version);
                return;
            }
            var clientWindow = new Client(server, endpoint);
            clientWindow.ShowDialog();
        }
    }

    public class RpcLibraryProcedure
    {
        public string FilePath { get; set; }
        public Guid InterfaceId { get; set; }
        public Version InterfaceVersion { get; set; }
        public string Name { get; set; }

    }
}
