//
// Copyright (c) 2022-present, Trail of Bits, Inc.
// All rights reserved.
//
// This source code is licensed in accordance with the terms specified in
// the LICENSE file found in the root directory of this source tree.
//
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Forms;
using RpcInvestigator.Util;

namespace RpcInvestigator.Windows.Controls
{
    public sealed class SnifferGraph
    {
        private readonly RpcLibrary m_Library;
        private readonly Dictionary<long, string> m_PidLookupCache = new();
        private readonly ActivityGraph m_Graph;

        public SnifferGraph(Panel host, RpcLibrary library, SnifferCallbackTable callbacks)
        {
            m_Library = library;
            m_Graph = new ActivityGraph
            {
                Dock = DockStyle.Fill,
                Visible = false
            };
            m_Graph.ServerClicked += id => callbacks.ShowRpcServerDetailsCallback(id.ToString());
            host.Controls.Add(m_Graph);
        }

        public void ToggleVisibility(bool visible) => m_Graph.Visible = visible;

        public void Update(List<ParsedEtwEvent> events)
        {
            foreach (var evt in events)
            {
                if (evt.ActivityId == Guid.Empty || evt.ProcessId == Environment.ProcessId ||
                    evt.UserDataProperties == null ||
                    !evt.UserDataProperties.TryGetValue("InterfaceUuid", out var text) ||
                    !Guid.TryParse(text, out var id))
                {
                    continue;
                }

                m_Graph.AddActivity(evt.ActivityId, id,
                    () => ServerLabel(id, text), () => ProcessLabel(evt));
            }
        }

        private string ServerLabel(Guid id, string text)
        {
            var servers = m_Library.Get(id);
            if (servers == null || servers.Count == 0)
            {
                return text;
            }

            var server = servers[0];
            var name = string.IsNullOrEmpty(server.ServiceName) ? server.FilePath : server.ServiceName;
            return string.IsNullOrEmpty(name) ? text : name + Environment.NewLine + text;
        }

        private string ProcessLabel(ParsedEtwEvent evt)
        {
            if (!m_PidLookupCache.TryGetValue(evt.ProcessStartKey, out var name))
            {
                try
                {
                    using var process = Process.GetProcessById((int)evt.ProcessId);
                    name = $"{process.ProcessName}({evt.ProcessId})";
                }
                catch (Exception ex) when (ex is ArgumentException or InvalidOperationException
                    or System.ComponentModel.Win32Exception or NotSupportedException)
                {
                    name = $"[{evt.ProcessId}]";
                }
                m_PidLookupCache.Add(evt.ProcessStartKey, name);
            }
            return name;
        }

        public void Reset()
        {
            m_PidLookupCache.Clear();
            m_Graph.Clear();
        }

        public void SaveAsImage()
        {
            if (m_Graph.IsEmpty)
            {
                return;
            }
            using var dialog = new SaveFileDialog
            {
                Filter = "PNG image (*.png)|*.png",
                DefaultExt = "png",
                FileName = "Activity.png"
            };
            if (dialog.ShowDialog(m_Graph) != DialogResult.OK)
            {
                return;
            }
            try
            {
                using var file = dialog.OpenFile();
                m_Graph.WritePng(file);
            }
            catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException
                or System.Runtime.InteropServices.ExternalException)
            {
                MessageBox.Show(m_Graph, $"Unable to save {dialog.FileName}: {ex.Message}");
            }
        }
    }
}
