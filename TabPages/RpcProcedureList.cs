//
// Copyright (c) 2022-present, Trail of Bits, Inc.
// All rights reserved.
//
// This source code is licensed in accordance with the terms specified in
// the LICENSE file found in the root directory of this source tree.
//
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using RpcInvestigator.Windows.Controls;
using NtApiDotNet;
using NtApiDotNet.Ndr;
using System.Diagnostics;

namespace RpcInvestigator
{
    using static TraceLogger;

    public class RpcProcedureList : TabPage
    {
        private readonly DetailsList<NdrProcedureDefinition> m_Listview;

        public RpcProcedureList()
        {
            m_Listview = new DetailsList<NdrProcedureDefinition>("RpcProcedureListview");
            m_Listview.RowTemplate.Height = 125;
            m_Listview.DefaultCellStyle.Alignment = DataGridViewContentAlignment.TopLeft;
            m_Listview.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            m_Listview.SetValue(nameof(NdrProcedureDefinition.Params), row =>
                row.Params == null ? "<null>" : string.Join(Environment.NewLine, row.Params));
            m_Listview.SetValue(nameof(NdrProcedureDefinition.DispatchFunction),
                row => $"0x{row.DispatchFunction:X}");
            Controls.Add(m_Listview);
        }

        public void Build(string Name, List<NdrProcedureDefinition> Procedures)
        {
            this.Name = Name + " Procedures";
            Text = BuildTabTitle(Name);
            ImageIndex = 2;
            try
            {
                using (NtToken token = NtProcess.Current.OpenToken())
                {
                    if (Procedures.Count > 0)
                    {
                        m_Listview.SetRows(Procedures);
                    }
                }
            }
            catch (Exception ex)
            {
                Trace(TraceLoggerType.RpcProcedureList,
                    TraceEventType.Error,
                    "Unable to retrieve RPC procedure list: " + ex.Message);
            }
        }

        public int GetCount() => m_Listview.Models.Count;

        private static string BuildTabTitle(string Name)
        {
            var name = Name;
            if (name.Length > 30)
            {
                name = name.Substring(0, 15) + "..." + name.Substring(
                    name.Length - 15, 15);
            }
            return "Procedures for " + name;
        }
    }
}
