//
// Copyright (c) 2022-present, Trail of Bits, Inc.
// All rights reserved.
//
// This source code is licensed in accordance with the terms specified in
// the LICENSE file found in the root directory of this source tree.
//
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Folding;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Indentation.CSharp;
using ICSharpCode.AvalonEdit.Search;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms.Integration;
using System.Windows.Media;

namespace RpcInvestigator.Windows.Controls
{
    internal sealed class SourceEditor : ElementHost
    {
        private readonly TextEditor editor = new TextEditor
        {
            FontFamily = new FontFamily("Consolas"),
            FontSize = 14,
            ShowLineNumbers = true,
            SyntaxHighlighting = HighlightingManager.Instance.GetDefinition("C#")
        };
        private readonly FoldingManager folding;

        public SourceEditor()
        {
            editor.Options.ConvertTabsToSpaces = true;
            editor.TextArea.IndentationStrategy = new CSharpIndentationStrategy(editor.Options);
            SearchPanel.Install(editor);
            folding = FoldingManager.Install(editor.TextArea);
            Child = editor;
        }

        // Folded sections are part of the same editable document.
        internal string Source => editor.Text;

        internal void LoadSource(string source)
        {
            var tree = CSharpSyntaxTree.ParseText(source);
            var root = tree.GetRoot();
            var methods = root.DescendantNodes().OfType<MethodDeclarationSyntax>()
                .Where(method => method.Identifier.ValueText == "Run"
                    && method.Modifiers.Any(SyntaxKind.PublicKeyword)
                    && method.Modifiers.Any(SyntaxKind.AsyncKeyword)
                    && method.ReturnType.ToString() == "Task<bool>"
                    && method.ParameterList.Parameters.Count == 0)
                .ToArray();
            if (methods.Length != 1)
            {
                throw new InvalidOperationException("Unexpected source code layout.");
            }

            var line = tree.GetText().Lines.GetLineFromPosition(methods[0].Identifier.SpanStart);
            folding.Clear();
            editor.Text = source;
            FoldRegions(root, line.Start);
            editor.Select(line.Start, line.Span.Length);
            editor.ScrollToLine(line.LineNumber + 1);
        }

        private void FoldRegions(SyntaxNode root, int selectedLine)
        {
            var starts = new Stack<SyntaxTrivia>();
            foreach (var trivia in root.DescendantTrivia())
            {
                if (trivia.IsKind(SyntaxKind.RegionDirectiveTrivia))
                {
                    starts.Push(trivia);
                }
                else if (trivia.IsKind(SyntaxKind.EndRegionDirectiveTrivia)
                    && starts.TryPop(out var start))
                {
                    var section = folding.CreateFolding(start.SpanStart, trivia.Span.End);
                    section.Title = start.ToString().Trim();
                    section.IsFolded = section.Title != "#region Client Implementation"
                        && (selectedLine < section.StartOffset || selectedLine >= section.EndOffset);
                }
            }
        }
    }
}
