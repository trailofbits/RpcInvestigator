//
// Copyright (c) 2022-present, Trail of Bits, Inc.
// All rights reserved.
//
// This source code is licensed in accordance with the terms specified in
// the LICENSE file found in the root directory of this source tree.
//
using RpcInvestigator.Util;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace RpcInvestigator.Windows.Controls
{
    // The capture stays in arrival order for export. In the normal unsorted
    // view the grid indexes that same list, even while new batches arrive.
    internal sealed class EventRows
    {
        private static readonly Dictionary<string, PropertyInfo> Fields =
            typeof(ParsedEtwEvent).GetProperties()
                .Where(p => p.Name != nameof(ParsedEtwEvent.UserDataProperties))
                .ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);

        public static IEnumerable<string> FieldNames => Fields.Keys;

        private readonly List<ParsedEtwEvent> events = new();
        private readonly Dictionary<string, string> filters = new();
        private readonly HashSet<Guid> collapsed = new();
        private readonly Dictionary<int, Guid> headings = new();
        private List<ParsedEtwEvent> view;
        public IReadOnlyList<ParsedEtwEvent> Rows => view ?? events;
        public IReadOnlyList<ParsedEtwEvent> Events => events;
        public string SortColumn { get; private set; }
        public bool Descending { get; private set; }
        public bool Grouped { get; private set; }

        private static object Value(ParsedEtwEvent item, string column)
        {
            if (Fields.TryGetValue(column, out var property))
            {
                var value = property.GetValue(item);
                if (value is List<string> keywords)
                {
                    return string.Join(", ", keywords);
                }
                if (value != null)
                {
                    return value is IComparable ? value : value.ToString();
                }
            }
            return item.UserDataProperties?.GetValueOrDefault(column);
        }

        public static string Text(ParsedEtwEvent item, string column)
        {
            var text = Value(item, column)?.ToString() ?? "";
            if (column.Equals(nameof(item.ProcessId), StringComparison.OrdinalIgnoreCase)
                || column.Equals(nameof(item.ThreadId), StringComparison.OrdinalIgnoreCase)
                || column == nameof(item.UserSid) || column.StartsWith("Params-", StringComparison.Ordinal))
            {
                return text;
            }
            return long.TryParse(text, out long number) ? $"0x{number:X}" : text;
        }

        public void Add(List<ParsedEtwEvent> batch)
        {
            events.AddRange(batch);
            if (view != null)
            {
                Refresh();
            }
        }

        public void Clear()
        {
            events.Clear();
            collapsed.Clear();
            Refresh();
        }

        public void SortBy(string column)
        {
            Descending = SortColumn == column && !Descending;
            SortColumn = column;
            Refresh();
        }

        public string FilterFor(string column) => filters.GetValueOrDefault(column, "");

        public void FilterBy(string column, string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                filters.Remove(column);
            }
            else
            {
                filters[column] = text;
            }
            Refresh();
        }

        public void SetColumns(IEnumerable<string> columns)
        {
            foreach (var name in filters.Keys.Except(columns).ToList())
            {
                filters.Remove(name);
            }
            if (SortColumn != null && !columns.Contains(SortColumn))
            {
                SortColumn = null;
            }
            Refresh();
        }

        public void GroupByActivity(bool enabled)
        {
            Grouped = enabled;
            collapsed.Clear();
            Refresh();
        }

        public bool IsHeading(int index) => headings.ContainsKey(index);

        public string Heading(int index)
        {
            var id = headings[index];
            return (collapsed.Contains(id) ? "+ " : "− ") + "Activity ID: " + id;
        }

        public void ToggleGroup(int index)
        {
            var id = headings[index];
            if (!collapsed.Remove(id))
            {
                collapsed.Add(id);
            }
            Refresh();
        }

        private void Refresh()
        {
            headings.Clear();
            IEnumerable<ParsedEtwEvent> matches = events;
            foreach (var (column, text) in filters)
            {
                matches = matches.Where(item =>
                    Text(item, column).Contains(text, StringComparison.OrdinalIgnoreCase));
            }
            if (SortColumn != null)
            {
                matches = Descending
                    ? matches.OrderByDescending(item => Value(item, SortColumn))
                    : matches.OrderBy(item => Value(item, SortColumn));
            }

            if (!Grouped)
            {
                view = matches == events ? null : matches.ToList();
                return;
            }

            // Headings are display rows only. ActivityId need not be a visible column.
            view = new List<ParsedEtwEvent>();
            foreach (var group in matches.GroupBy(item => item.ActivityId))
            {
                headings.Add(view.Count, group.Key);
                view.Add(null);
                if (!collapsed.Contains(group.Key))
                {
                    view.AddRange(group);
                }
            }
        }
    }
}
