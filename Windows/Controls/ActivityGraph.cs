//
// Copyright (c) 2022-present, Trail of Bits, Inc.
// All rights reserved.
//
// This source code is licensed in accordance with the terms specified in
// the LICENSE file found in the root directory of this source tree.
//
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace RpcInvestigator.Windows.Controls
{
    // A bipartite diagram. Shared processes appear once, with one arrow per activity.
    internal class ActivityGraph : Control
    {
        private const int MaxVisibleCalls = 11;
        private const float Gap = 16;

        internal class Node
        {
            public string Text;
            public RectangleF Bounds;
            public bool IsSummary;
        }

        internal sealed class Server : Node
        {
            public readonly List<Node> Sources = new();
            public int Hidden;
        }

        private readonly HashSet<Guid> m_Activities = new();
        private readonly Dictionary<string, Node> m_Processes = new();
        private readonly List<Node> m_Sources = new();
        private readonly Dictionary<Guid, Server> m_Servers = new();
        private SizeF m_Size;
        private bool m_LayoutDirty;
        private float m_Scale;
        private PointF m_Origin;
        private Point m_Previous;
        private bool m_Navigating;

        public event Action<Guid> ServerClicked;
        public bool IsEmpty => m_Servers.Count == 0;
        internal IReadOnlyDictionary<Guid, Server> Servers => m_Servers;

        public ActivityGraph()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Color.White;
            AccessibleName = "Activity graph";
        }

        public void AddActivity(Guid activity, Guid id, Func<string> serverLabel, Func<string> processLabel)
        {
            if (!m_Activities.Add(activity))
            {
                return;
            }
            if (!m_Servers.TryGetValue(id, out var server))
            {
                server = new Server { Text = serverLabel() };
                m_Servers.Add(id, server);
            }

            if (server.Sources.Count >= MaxVisibleCalls)
            {
                if (server.Hidden++ == 0)
                {
                    var summary = new Node { IsSummary = true };
                    m_Sources.Add(summary);
                    server.Sources.Add(summary);
                }
                server.Sources[^1].Text = $"+{server.Hidden} more...";
            }
            else
            {
                var name = processLabel();
                if (!m_Processes.TryGetValue(name, out var process))
                {
                    process = new Node { Text = name };
                    m_Processes.Add(name, process);
                    m_Sources.Add(process);
                }
                server.Sources.Add(process);
            }
            if (m_Activities.Count == 1 || !m_LayoutDirty)
            {
                m_LayoutDirty = true;
                Invalidate();
            }
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            m_LayoutDirty = true;
        }

        public void Clear()
        {
            m_Servers.Clear();
            m_Processes.Clear();
            m_Sources.Clear();
            m_Activities.Clear();
            m_Size = SizeF.Empty;
            m_LayoutDirty = false;
            m_Scale = 0;
            Invalidate();
        }

        private void Arrange(Graphics g)
        {
            if (!m_LayoutDirty)
            {
                return;
            }

            var left = MeasureColumn(g, m_Sources);
            var right = MeasureColumn(g, m_Servers.Values);
            m_Size = new SizeF(left.Width + right.Width + 10 * Gap,
                Math.Max(left.Height, right.Height) + 2 * Gap);
            PositionColumn(m_Sources, Gap, left);
            PositionColumn(m_Servers.Values, m_Size.Width - right.Width - Gap, right);
            m_LayoutDirty = false;
        }

        private SizeF MeasureColumn(Graphics g, IEnumerable<Node> nodes)
        {
            float width = 0, height = 0;
            foreach (var node in nodes)
            {
                var size = g.MeasureString(node.Text, Font);
                size.Width += Gap;
                size.Height += Gap;
                node.Bounds = new RectangleF(PointF.Empty, size);
                width = Math.Max(width, size.Width);
                height += size.Height + Gap;
            }
            return new SizeF(width, height - Gap);
        }

        private void PositionColumn(IEnumerable<Node> nodes, float x, SizeF size)
        {
            var y = (m_Size.Height - size.Height) / 2;
            foreach (var node in nodes)
            {
                node.Bounds = new RectangleF(x, y, size.Width, node.Bounds.Height);
                y += node.Bounds.Height + Gap;
            }
        }

        private void DrawDiagram(Graphics g, PointF origin, float scale)
        {
            var state = g.Save();
            g.TranslateTransform(origin.X, origin.Y);
            g.ScaleTransform(scale, scale);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using var cap = new AdjustableArrowCap(4, 5);
            using var edge = new Pen(Color.DimGray, 1.5f) { CustomEndCap = cap };
            foreach (var server in m_Servers.Values)
            {
                for (int i = 0; i < server.Sources.Count; i++)
                {
                    var source = server.Sources[i].Bounds;
                    var y = server.Bounds.Top + server.Bounds.Height * (i + 1) / (server.Sources.Count + 1);
                    g.DrawLine(edge, source.Right, source.Top + source.Height / 2, server.Bounds.Left, y);
                }
            }

            using var format = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap
            };
            void DrawNode(Node node, Brush fill)
            {
                g.FillRectangle(fill, node.Bounds);
                g.DrawString(node.Text, Font, node.IsSummary ? Brushes.Black : Brushes.White,
                    node.Bounds, format);
            }
            foreach (var source in m_Sources)
            {
                DrawNode(source, source.IsSummary ? Brushes.LightBlue : Brushes.RoyalBlue);
            }
            foreach (var server in m_Servers.Values)
            {
                DrawNode(server, Brushes.Firebrick);
            }
            g.Restore(state);
        }

        // Zero scale follows the whole diagram until the user zooms in.
        private float Fit => Math.Min(ClientSize.Width / m_Size.Width, ClientSize.Height / m_Size.Height);
        private float ViewScale => Math.Max(Fit, m_Scale);

        private void ConstrainView()
        {
            static float Bound(float offset, float space) =>
                space < 0 ? Math.Clamp(offset, space, 0) : space / 2;

            m_Origin.X = Bound(m_Origin.X, ClientSize.Width - m_Size.Width * ViewScale);
            m_Origin.Y = Bound(m_Origin.Y, ClientSize.Height - m_Size.Height * ViewScale);
        }

        private RectangleF Overview
        {
            get
            {
                if (m_Scale <= Fit)
                {
                    return RectangleF.Empty;
                }
                var scale = Math.Min(140 / m_Size.Width, 100 / m_Size.Height);
                var size = new SizeF(m_Size.Width * scale, m_Size.Height * scale);
                return new RectangleF(ClientSize.Width - size.Width - 8, 8, size.Width, size.Height);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (IsEmpty || ClientSize.Width == 0 || ClientSize.Height == 0)
            {
                return;
            }

            var g = e.Graphics;
            Arrange(g);
            ConstrainView();
            DrawDiagram(g, m_Origin, ViewScale);
            var map = Overview;
            if (!map.IsEmpty)
            {
                g.FillRectangle(Brushes.AliceBlue, map);
                var factor = map.Width / m_Size.Width;
                DrawDiagram(g, map.Location, factor);
                var visible = RectangleF.Intersect(map, new RectangleF(
                    map.X - m_Origin.X * factor / ViewScale, map.Y - m_Origin.Y * factor / ViewScale,
                    ClientSize.Width * factor / ViewScale, ClientSize.Height * factor / ViewScale));
                g.DrawRectangle(Pens.Black, visible.X, visible.Y, visible.Width, visible.Height);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (IsEmpty || m_Size.IsEmpty || Fit <= 0)
            {
                return;
            }
            var oldScale = ViewScale;
            var next = oldScale * MathF.Pow(1.2f, e.Delta / 120f);
            m_Scale = next <= Fit ? 0 : Math.Min(next, Math.Max(4, Fit * 4));
            m_Origin.X = e.X - (e.X - m_Origin.X) * ViewScale / oldScale;
            m_Origin.Y = e.Y - (e.Y - m_Origin.Y) * ViewScale / oldScale;
            ConstrainView();
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || IsEmpty || m_Size.IsEmpty || Fit <= 0)
            {
                return;
            }
            Focus();
            m_Previous = e.Location;
            m_Navigating = Overview.Contains(e.Location);
            if (m_Navigating)
            {
                Navigate(e.Location);
                return;
            }
            var p = new PointF((e.X - m_Origin.X) / ViewScale, (e.Y - m_Origin.Y) / ViewScale);
            foreach (var (id, server) in m_Servers)
            {
                if (server.Bounds.Contains(p))
                {
                    ServerClicked?.Invoke(id);
                    return;
                }
            }
            if (e.Clicks == 2)
            {
                m_Scale = 0;
                Invalidate();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (e.Button == MouseButtons.Left && Capture && !IsEmpty && m_Scale > Fit)
            {
                Navigate(e.Location);
            }
        }

        private void Navigate(Point point)
        {
            if (m_Navigating)
            {
                var map = Overview;
                m_Origin.X = ClientSize.Width / 2f - (point.X - map.X) * m_Size.Width * ViewScale / map.Width;
                m_Origin.Y = ClientSize.Height / 2f - (point.Y - map.Y) * m_Size.Height * ViewScale / map.Height;
            }
            else
            {
                m_Origin.X += point.X - m_Previous.X;
                m_Origin.Y += point.Y - m_Previous.Y;
            }
            m_Previous = point;
            ConstrainView();
            Invalidate();
        }

        // Export the entire diagram independently of the current viewport.
        internal void WritePng(Stream output)
        {
            using var screen = CreateGraphics();
            Arrange(screen);
            const float maxDimension = 8192;
            var scale = Math.Min(1, maxDimension / Math.Max(m_Size.Width, m_Size.Height));
            using var image = new Bitmap((int)Math.Ceiling(m_Size.Width * scale),
                (int)Math.Ceiling(m_Size.Height * scale));
            image.SetResolution(screen.DpiX, screen.DpiY);
            using (var g = Graphics.FromImage(image))
            {
                g.Clear(BackColor);
                DrawDiagram(g, PointF.Empty, scale);
            }
            image.Save(output, ImageFormat.Png);
        }
    }
}
