//
// Copyright (c) 2022-present, Trail of Bits, Inc.
// All rights reserved.
//
// This source code is licensed in accordance with the terms specified in
// the LICENSE file found in the root directory of this source tree.
//
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RpcInvestigator.Windows.Controls;
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace UnitTests
{
    [TestClass]
    public class GraphTests
    {
        [TestMethod]
        public void ReuseProcessesLimitArrowsAndResetActivityIds()
        {
            UiTest.Run(() =>
            {
                using var graph = new ActivityGraph();
                var activity = Guid.NewGuid();
                var first = Guid.NewGuid();
                var second = Guid.NewGuid();
                graph.AddActivity(activity, first, () => "One", () => "A");
                graph.AddActivity(activity, first, () => "Ignored", () => "Ignored");
                graph.AddActivity(Guid.NewGuid(), second, () => "Two", () => "A");

                var server = graph.Servers[first];
                Assert.AreEqual(2, graph.Servers.Count);
                Assert.AreEqual(1, server.Sources.Count);
                Assert.AreSame(server.Sources[0], graph.Servers[second].Sources[0]);

                for (int i = 0; i < 12; i++)
                {
                    var repeated = Guid.NewGuid();
                    graph.AddActivity(repeated, first, () => "One", () => "B");
                    graph.AddActivity(repeated, first, () => "One", () => "B");
                }
                Assert.AreEqual(12, server.Sources.Count);
                Assert.AreEqual("+2 more...", server.Sources[^1].Text);
                Assert.AreEqual(1, graph.Servers[second].Sources.Count);

                graph.Clear();
                Assert.IsTrue(graph.IsEmpty);
                graph.AddActivity(activity, first, () => "New", () => "C");
                Assert.AreEqual("New", graph.Servers[first].Text);
                Assert.AreEqual("C", graph.Servers[first].Sources[0].Text);
            });
        }

        [TestMethod]
        public void ZoomKeepsServerClickableAndExportsTheWholeGraph()
        {
            UiTest.Run(() =>
            {
                using var graph = new TestGraph { Size = new Size(800, 600) };
                var server = Guid.NewGuid();
                graph.AddActivity(Guid.NewGuid(), server, () => "Example\nTarget", () => "Source");
                using var image = new Bitmap(graph.Width, graph.Height);
                graph.DrawToBitmap(image, graph.ClientRectangle);

                Point target = FindColor(image, Color.Firebrick);
                Point source = FindColor(image, Color.RoyalBlue);
                Assert.IsTrue(source.X < target.X);
                Guid? selected = null;
                graph.ServerClicked += id => selected = id;
                graph.ClickAt(source);
                Assert.IsNull(selected);
                graph.ZoomAt(target);
                graph.DrawToBitmap(image, graph.ClientRectangle);
                graph.ClickAt(target);
                Assert.AreEqual(server, selected);

                using var output = new MemoryStream();
                graph.WritePng(output);
                output.Position = 0;
                using var png = new Bitmap(output);
                Assert.AreEqual(ImageFormat.Png.Guid, png.RawFormat.Guid);
                Assert.IsTrue(FindColor(png, Color.RoyalBlue).X < FindColor(png, Color.Firebrick).X);
            });
        }

        private static Point FindColor(Bitmap image, Color color)
        {
            // Both columns are centered vertically for a single edge.
            for (int x = 0; x < image.Width; x++)
            {
                if (image.GetPixel(x, image.Height / 2).ToArgb() == color.ToArgb())
                {
                    return new Point(x + 2, image.Height / 2);
                }
            }
            throw new AssertFailedException($"Missing graph node color {color.Name}.");
        }

        private sealed class TestGraph : ActivityGraph
        {
            public void ClickAt(Point location) =>
                OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, location.X, location.Y, 0));

            public void ZoomAt(Point location) =>
                OnMouseWheel(new MouseEventArgs(MouseButtons.None, 0, location.X, location.Y, 120));
        }
    }
}
