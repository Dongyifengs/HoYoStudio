using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AnimeStudio.GUI
{
    internal sealed class AssetNameBrowser : Form
    {
        private readonly MainForm parent;
        private readonly string path;
        internal readonly Game Game;
        private readonly ListView rows = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, VirtualMode = true, HideSelection = false };
        private readonly CheckedListBox types = new() { Dock = DockStyle.Fill, CheckOnClick = true };
        private readonly TextBox search = new() { Width = 190, PlaceholderText = "搜索名称或容器路径" };
        private readonly Label status = new() { AutoSize = true, Padding = new Padding(4) };
        private readonly Button load = new() { Text = "加载勾选类型", AutoSize = true };
        private readonly Button selected = new() { Text = "加载选中行", AutoSize = true };
        private readonly Panel side = new() { Dock = DockStyle.Left, Width = 180 };
        private readonly FlowLayoutPanel bar = new() { Dock = DockStyle.Top, AutoSize = true };
        private readonly System.Windows.Forms.Timer debounce = new() { Interval = 200 };
        private AssetNameIndex index;
        private List<AssetEntry> page = new();
        private int pageStart = -1;
        private bool initializing, querying, pending, embedded, released;
        private int revision;
        private string loadedSearch = "";
        private ClassIDType[] loadedTypes;
        private readonly Button toggleTypes = new() { Text = "类型筛选", AutoSize = true, Visible = false };
        private record TypeChoice(ClassIDType Type, long Count)
        {
            public override string ToString() => $"{Type} ({Count:N0})";
        }

        internal AssetNameBrowser(MainForm parent, string path, Game game)
        {
            this.parent = parent;
            this.path = path;
            Game = game;
            Text = "资源列表（按需加载）";
            WindowState = FormWindowState.Maximized;
            foreach (var (title, width) in new[] { ("名称", 260), ("容器", 270), ("类型", 140), ("路径 ID", 150), ("来源文件", 450) })
                rows.Columns.Add(title, width);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
            var all = new Button { Text = "全选", AutoSize = true };
            var none = new Button { Text = "清空", AutoSize = true };
            buttons.Controls.AddRange([all, none]);
            side.Controls.Add(types);
            side.Controls.Add(buttons);
            bar.Controls.AddRange([toggleTypes, search, load, selected, status]);
            toggleTypes.Click += (_, _) => side.Visible = !side.Visible;
            Controls.Add(rows);
            Controls.Add(side);
            Controls.Add(bar);
            rows.RetrieveVirtualItem += (_, e) =>
            {
                var entry = EntryAt(e.ItemIndex);
                e.Item = new ListViewItem([entry.Name, entry.Container, entry.Type.ToString(), entry.PathID.ToString(), entry.Source]);
            };
            all.Click += (_, _) => CheckAll(true);
            none.Click += (_, _) => CheckAll(false);
            types.ItemCheck += (_, _) => Schedule();
            search.TextChanged += (_, _) => Schedule();
            debounce.Tick += async (_, _) => { debounce.Stop(); await RefreshResults(); };
            Shown += async (_, _) => await RefreshResults();
            load.Click += (_, _) => LoadMatches();
            selected.Click += async (_, _) => await LoadRows();
            rows.DoubleClick += async (_, _) => { if (!embedded) await LoadRows(); };
            rows.SelectedIndexChanged += async (_, _) =>
            {
                if (embedded && !querying && rows.SelectedIndices.Count == 1)
                    await PreviewCurrent();
            };
        }

        private void CheckAll(bool value)
        {
            initializing = true;
            for (int i = 0; i < types.Items.Count; i++) types.SetItemChecked(i, value);
            initializing = false;
            Schedule();
        }

        private void Schedule()
        {
            if (initializing || released) return;
            revision++;
            pending = true;
            rows.Enabled = load.Enabled = selected.Enabled = false;
            debounce.Stop();
            debounce.Start();
        }

        private async Task RefreshResults()
        {
            if (querying || released) return;
            querying = true;
            try
            {
                do
                {
                    pending = false;
                    int version = revision;
                    string term = search.Text.Trim();
                    var checkedTypes = types.CheckedItems.Cast<TypeChoice>().Select(c => c.Type).ToArray();
                    bool first = types.Items.Count == 0;
                    bool everyType = checkedTypes.Length == types.Items.Count;
                    status.Text = "正在读取索引…";
                    var next = new AssetNameIndex(path);
                    try
                    {
                        var result = await Task.Run(() => (types: first ? next.TypeCounts() : null,
                            count: checked((int)next.Select(term, everyType ? loadedTypes : checkedTypes, loadedSearch))));
                        if (released || version != revision) continue;
                        if (first)
                        {
                            initializing = true;
                            foreach (var pair in result.types.Where(p => loadedTypes == null || loadedTypes.Contains(p.Key)).OrderBy(p => p.Key.ToString()))
                                types.Items.Add(new TypeChoice(pair.Key, pair.Value), true);
                            initializing = false;
                        }
                        rows.VirtualListSize = 0;
                        rows.SelectedIndices.Clear();
                        index?.Dispose();
                        index = next;
                        next = null;
                        pageStart = -1;
                        rows.VirtualListSize = result.count;
                        status.Text = $"{result.count:N0} 项";
                        rows.Enabled = selected.Enabled = load.Enabled = result.count > 0;
                    }
                    finally { next?.Dispose(); }
                } while (pending && !released);
            }
            catch (Exception ex) { if (!released) status.Text = $"读取失败：{ex.Message}"; }
            finally { querying = false; if (released) DeleteIndex(); }
        }

        private AssetEntry EntryAt(int row)
        {
            int start = row / 256 * 256;
            if (start != pageStart)
            {
                page = index.Page(start, 256);
                pageStart = start;
            }
            return page[row - start];
        }

        private void LoadMatches()
        {
            if (!parent.IsLoadingProject && !querying && !pending && index != null) parent.AttachIndex(this);
        }

        internal IEnumerable<List<AssetEntry>> ExportBatches(ExportFilter filter)
        {
            if (filter == ExportFilter.Selected)
            {
                foreach (var batch in rows.SelectedIndices.Cast<int>().Select(EntryAt).Chunk(256))
                    yield return batch.ToList();
                yield break;
            }
            if (filter == ExportFilter.All)
            {
                using var all = new AssetNameIndex(path);
                long total = all.Select(loadedSearch, loadedTypes);
                for (long start = 0; start < total; start += 256)
                    yield return all.Page(start, 256);
                yield break;
            }
            for (int start = 0; start < rows.VirtualListSize; start += 256)
                yield return index.Page(start, 256);
        }

        private async Task LoadRows()
        {
            if (parent.IsLoadingProject || querying || pending) return;
            if (rows.SelectedIndices.Count == 0) { status.Text = "请先选择资源行。"; return; }
            var entries = rows.SelectedIndices.Cast<int>().Select(EntryAt).ToList();
            await parent.LoadIndexEntries(Game, entries, false);
        }

        private bool previewing;
        private async Task PreviewCurrent()
        {
            if (previewing || parent.IsLoadingProject) return;
            previewing = true;
            try
            {
                while (!released && rows.SelectedIndices.Count == 1)
                {
                    int row = rows.SelectedIndices[0];
                    var entry = EntryAt(row);
                    await parent.LoadIndexEntries(Game, [entry], true);
                    if (released || rows.SelectedIndices.Count != 1 || rows.SelectedIndices[0] == row) break;
                }
            }
            finally { previewing = false; }
        }

        internal void Embed(TabPage tab)
        {
            if (Visible)
            {
                Hide();
                loadedSearch = search.Text.Trim();
                if (types.CheckedItems.Count != types.Items.Count)
                    loadedTypes = types.CheckedItems.Cast<TypeChoice>().Select(x => x.Type).ToArray();
                initializing = true;
                for (int i = types.Items.Count - 1; i >= 0; i--)
                    if (!types.GetItemChecked(i)) types.Items.RemoveAt(i);
                search.Clear();
                initializing = false;
            }
            toggleTypes.Visible = true;
            Owner = null;
            embedded = true;
            WindowState = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.None;
            TopLevel = false;
            Dock = DockStyle.Fill;
            side.Visible = load.Visible = selected.Visible = false;
            tab.Controls.Add(this);
            Show();
            BringToFront();
        }

        private void DeleteIndex()
        {
            try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !released)
            {
                released = true;
                debounce.Dispose();
                rows.VirtualListSize = 0;
                index?.Dispose();
                if (!querying) DeleteIndex();
            }
            base.Dispose(disposing);
        }
    }
}
