//
// Copyright (c) 2022-present, Trail of Bits, Inc.
// All rights reserved.
//
// This source code is licensed in accordance with the terms specified in
// the LICENSE file found in the root directory of this source tree.
//
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Folding;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RpcInvestigator.Windows.Controls;
using System;
using System.Linq;

namespace UnitTests
{
    [TestClass]
    public class EditorTests
    {
        private const string Signature = "    public async Task<bool> Run()";
        private const string Sample =
            "class Example {\n" +
            "#region Helpers\n" +
            "    // public async Task<bool> Run()\n" +
            "    const string Label = \"#region Sample\";\n" +
            "#endregion\n" +
            "#region Client Implementation\n" +
            Signature + "\n" +
            "    { return true; }\n" +
            "#endregion\n" +
            "}\n";

        [DataTestMethod]
        [DataRow("\n")]
        [DataRow("\r\n")]
        public void FoldingPreservesSourceEditsAndReset(string newline)
        {
            UiTest.Run(() =>
            {
                using var host = new SourceEditor();
                var editor = (TextEditor)host.Child;
                string source = Sample.Replace("\n", newline);
                host.LoadSource(source);

                Assert.IsNotNull(editor.SyntaxHighlighting);
                Assert.IsTrue(editor.ShowLineNumbers);
                Assert.AreEqual(Signature, editor.SelectedText);
                var folds = (FoldingManager)editor.TextArea.TextView.Services
                    .GetService(typeof(FoldingManager));
                var sections = folds.AllFoldings.ToArray();
                Assert.AreEqual(2, sections.Length);
                Assert.IsTrue(sections[0].IsFolded);
                Assert.IsFalse(sections[1].IsFolded);
                Assert.AreEqual(source, host.Source);

                editor.Document.Replace(source.IndexOf("true", StringComparison.Ordinal), 4, "false");
                Assert.AreEqual(source.Replace("true", "false"), host.Source);
                editor.Document.UndoStack.Undo();
                Assert.AreEqual(source, host.Source);
                sections[0].IsFolded = false;
                editor.Document.Insert(0, "// edit\n");
                host.LoadSource(source);
                Assert.IsTrue(folds.AllFoldings.First().IsFolded);
                Assert.AreEqual(Signature, editor.SelectedText);
                Assert.AreEqual(source, host.Source);
                Assert.IsFalse(editor.Document.UndoStack.CanUndo);
            });
        }

        [TestMethod]
        public void InvalidLayoutLeavesEditsIntact()
        {
            UiTest.Run(() =>
            {
                using var host = new SourceEditor();
                host.LoadSource(Sample);
                Assert.ThrowsException<InvalidOperationException>(() => host.LoadSource(""));
                Assert.ThrowsException<InvalidOperationException>(() => host.LoadSource(Sample + Sample));
                Assert.AreEqual(Sample, host.Source);
            });
        }
    }
}
