using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Crm.Sdk.Messages;
using XrmToolBox.Extensibility;
using McTools.Xrm.Connection;
using Label = System.Windows.Forms.Label;

namespace D365.RoleCompare {
 public sealed class CompareControl : MultipleConnectionsPluginControlBase {
  internal const string Same = "Same", MissingB = "Missing in B", LowerB = "Lower in B", OnlyB = "Only in B", HigherB = "Higher in B";

  // FormusPro brand: Blue Azure leads, Magenta is an accent only (never on blue), white backgrounds.
  // Secondary palette (Dark Blue, Off White, Dark/Light Magenta) is used only inside the table.
  static readonly Color Accent = Color.FromArgb(0x0A, 0x48, 0x73), AccentDark = Color.FromArgb(0x06, 0x1A, 0x46), Magenta = Color.FromArgb(0xBB, 0x1C, 0x73),
   DarkMagenta = Color.FromArgb(0x7B, 0x13, 0x4D), LightMagenta = Color.FromArgb(0xF7, 0xD4, 0xE7), OffWhite = Color.FromArgb(0xEC, 0xF1, 0xF5),
   Page = Color.White, Muted = Color.FromArgb(0x66, 0x66, 0x66), Border = Color.FromArgb(0xD5, 0xDE, 0xE6);
  static readonly string Family = PickFont("Aptos", "Segoe UI");
  static string PickFont(params string[] names) { foreach (var n in names) using (var f = new Font(n, 10f)) if (string.Equals(f.Name, n, StringComparison.OrdinalIgnoreCase)) return n; return SystemFonts.DefaultFont.Name; }
  static readonly Font Base = new Font(Family, 10f), Bold = new Font(Family, 10f, FontStyle.Bold),
   Title = new Font(Family, 16f, FontStyle.Bold), Small = new Font(Family, 9f, FontStyle.Bold), Big = new Font(Family, 12f);

  readonly RoundCombo a = RoleCombo(), b = RoleCombo();
  readonly TextBox search = new TextBox { Dock = DockStyle.Fill, Font = Base, BorderStyle = BorderStyle.None };
  readonly RoundPanel searchBox = new RoundPanel { Width = 260, Height = 34, Radius = 17, Padding = new Padding(14, 8, 14, 4), Margin = new Padding(0, 0, 12, 0) };
  readonly Button load = Btn("Load roles", false), compare = Btn("Compare", true), swap = Btn("⇄", false), add = Btn("Add Roles", true), exportBtn = Btn("Export ▾", false);
  readonly RoundToggle[] tabs = new RoundToggle[4];
  readonly Label status = new Label { AutoSize = true, ForeColor = Muted, Font = Base, Text = "Connect, then click Load roles.", Margin = new Padding(16, 12, 0, 0) };
  readonly Label empty = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Font = Big, ForeColor = Muted, BackColor = Color.White };
  readonly DataGridView grid = new DataGridView();
  readonly ToolTip tip = new ToolTip();
  List<Result> results = new List<Result>(); bool busy; int generation; RoleItem roleA, roleB;
  // Each side has its own environment. Both point at the same Side when A and B share one.
  Side sideA = new Side { IsMain = true }, sideB; bool pendingForA;
  readonly LinkLabel envA = EnvLink(), envB = EnvLink();

  static RoundCombo RoleCombo() => new RoundCombo { Stroke = Border, FocusStroke = Accent, BackColor = Color.White, ForeColor = Accent, Dock = DockStyle.Fill, Font = Big, DropDownStyle = ComboBoxStyle.DropDown, AutoCompleteMode = AutoCompleteMode.None, Margin = new Padding(0, 2, 0, 0), MaxDropDownItems = 25 };
  static Button Btn(string text, bool primary) {
   return new RoundButton { Text = text, AutoSize = true, Font = primary ? Bold : Base, Padding = new Padding(16, 7, 16, 7), Margin = new Padding(6, 0, 0, 0), Radius = 8,
    Fill = primary ? Accent : Color.White, HoverFill = primary ? AccentDark : OffWhite, Stroke = primary ? Accent : Border, TextColor = primary ? Color.White : Accent,
    DisabledFill = primary ? Color.FromArgb(0xB4, 0xC3, 0xD0) : OffWhite, DisabledText = primary ? Color.White : Color.FromArgb(0x9A, 0xA8, 0xB4) };
  }
  readonly Label capA = Caption("OLD ROLE (A)"), capB = Caption("NEW ROLE (B)");
  static LinkLabel EnvLink() => new LinkLabel { AutoSize = true, Font = Small, LinkColor = Accent, ActiveLinkColor = AccentDark, VisitedLinkColor = Accent, LinkBehavior = LinkBehavior.HoverUnderline, Margin = new Padding(8, 0, 0, 2), Text = "change environment ▾" };
  static FlowLayoutPanel CaptionRow(params Control[] c) { var f = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0), Dock = DockStyle.Fill }; f.Controls.AddRange(c); return f; }
  static Label Caption(string t) => new Label { Text = t, AutoSize = true, Font = Small, ForeColor = Muted, Margin = new Padding(0, 0, 0, 2) };

  public CompareControl() {
   Font = Base; BackColor = Page; AutoScaleMode = AutoScaleMode.Font;

   // Header
   var header = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, BackColor = Color.White, Padding = new Padding(20, 14, 20, 10), ColumnCount = 3 };
   header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
   header.Controls.Add(new Label { Text = "Security Role Compare", Font = Title, ForeColor = Accent, AutoSize = true }, 0, 0);
   header.Controls.Add(status, 1, 0); header.Controls.Add(load, 2, 0);

   // Role pickers
   var pick = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, BackColor = Color.White, Padding = new Padding(20, 4, 20, 16), ColumnCount = 4, RowCount = 2 };
   pick.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); pick.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
   pick.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); pick.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
   pick.Controls.Add(CaptionRow(capA, envA), 0, 0); pick.Controls.Add(CaptionRow(capB, envB), 2, 0);
   pick.Controls.Add(a, 0, 1); pick.Controls.Add(swap, 1, 1); pick.Controls.Add(b, 2, 1); pick.Controls.Add(compare, 3, 1);
   swap.Margin = new Padding(10, 0, 10, 0); compare.Margin = new Padding(16, 0, 0, 0); tip.SetToolTip(swap, "Swap old and new");

   // Filter tabs + actions
   var bar = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(20, 12, 20, 10), ColumnCount = 2 };
   bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
   var tabPanel = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Dock = DockStyle.Fill, Margin = new Padding(0) };
   for (int i = 0; i < tabs.Length; i++) {
    var t = new RoundToggle { AutoSize = true, Font = Base, Padding = new Padding(14, 6, 14, 6), Margin = new Padding(0, 0, 8, 8),
     Fill = Color.White, HoverFill = OffWhite, Stroke = Border, TextColor = Accent, OnFill = Accent, OnHoverFill = AccentDark, OnText = Color.White };
    t.CheckedChanged += (s, e) => { if (t.Checked) RefreshGrid(); };
    tabs[i] = t; tabPanel.Controls.Add(t);
   }
   var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
   searchBox.Stroke = Border; searchBox.Controls.Add(search);
   search.GotFocus += (s, e) => searchBox.SetStroke(Accent); search.LostFocus += (s, e) => searchBox.SetStroke(Border);
   actions.Controls.AddRange(new Control[] { searchBox, add, exportBtn });
   bar.Controls.Add(tabPanel, 0, 0); bar.Controls.Add(actions, 1, 0);

   // Grid
   SetupGrid();
   var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 0, 20, 20), BackColor = Page };
   var frame = new RoundPanel { Dock = DockStyle.Fill, Radius = 12, Stroke = Border, Padding = new Padding(1), ClipChildren = true };
   frame.Controls.Add(grid); frame.Controls.Add(empty); body.Controls.Add(frame);

   Controls.Add(body); Controls.Add(bar); Controls.Add(new Panel { Dock = DockStyle.Top, Height = 3, BackColor = Magenta }); Controls.Add(pick); Controls.Add(header);

   var menu = new ContextMenuStrip { Font = Base };
   menu.Items.Add("Export rows shown", null, (s, e) => Save(false)); menu.Items.Add("Export everything", null, (s, e) => Save(true));
   exportBtn.Click += (s, e) => menu.Show(exportBtn, new Point(0, exportBtn.Height));
   load.Click += (s, e) => ExecuteMethod(LoadRoles); compare.Click += (s, e) => CompareRoles(); add.Click += (s, e) => AddRoles();
   swap.Click += (s, e) => Swap();
   WireFilter(a, () => sideA); WireFilter(b, () => sideB);
   envA.LinkClicked += (s, e) => ShowEnvMenu(envA, true); envB.LinkClicked += (s, e) => ShowEnvMenu(envB, false);
   sideB = sideA;
   search.TextChanged += (s, e) => RefreshGrid();
   a.TextChanged += (s, e) => { InvalidateResults(); UpdateCaptions(); }; b.TextChanged += (s, e) => { InvalidateResults(); UpdateCaptions(); };
   search.HandleCreated += (s, e) => SendMessage(search.Handle, 0x1501, (IntPtr)1, "Search table or privilege…");
   tabs[0].Checked = true; UpdateTabs(); SetBusy(false); RefreshGrid(); UpdateCaptions();
  }

  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);

  void SetupGrid() {
   grid.Dock = DockStyle.Fill; grid.ReadOnly = true; grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false; grid.AllowUserToResizeRows = false;
   grid.AutoGenerateColumns = false; grid.RowHeadersVisible = false; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; grid.MultiSelect = true;
   grid.BackgroundColor = Color.White; grid.BorderStyle = BorderStyle.None; grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal; grid.GridColor = Border;
   grid.EnableHeadersVisualStyles = false; grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
   grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing; grid.ColumnHeadersHeight = 38;
   grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = OffWhite, ForeColor = AccentDark, Font = Bold, Padding = new Padding(8, 0, 0, 0), SelectionBackColor = OffWhite, SelectionForeColor = AccentDark };
   grid.DefaultCellStyle = new DataGridViewCellStyle { Font = Base, ForeColor = Accent, Padding = new Padding(8, 0, 8, 0), SelectionBackColor = Color.FromArgb(0xD3, 0xE0, 0xEA), SelectionForeColor = AccentDark };
   grid.RowTemplate.Height = 32; grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
   void Col(string prop, string head, int weight) => grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = prop, HeaderText = head, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable });
   Col("Table", "Table", 18); Col("LogicalName", "Logical name", 16); Col("Operation", "Operation", 8); Col("Privilege", "Privilege", 22);
   Col("A", "Old role (A)", 15); Col("B", "New role (B)", 15); Col("Change", "Change", 12);
   grid.CellFormatting += (s, e) => {
    if (e.RowIndex < 0 || grid.Columns[e.ColumnIndex].DataPropertyName != "Change") return;
    var r = grid.Rows[e.RowIndex].DataBoundItem as Result; if (r == null) return;
    e.Value = ChangeText(r); e.FormattingApplied = true;
    Color bg, fg;
    switch (r.Change) {
     case MissingB: bg = LightMagenta; fg = DarkMagenta; break;
     case LowerB: bg = Color.White; fg = Magenta; break;
     case OnlyB: bg = OffWhite; fg = Accent; break;
     case HigherB: bg = Color.White; fg = Accent; break;
     default: return;
    }
    e.CellStyle.BackColor = bg; e.CellStyle.ForeColor = fg; e.CellStyle.Font = Bold; e.CellStyle.SelectionBackColor = bg; e.CellStyle.SelectionForeColor = fg;
   };
   grid.DataBindingComplete += (s, e) => grid.ClearSelection(); grid.VisibleChanged += (s, e) => grid.ClearSelection();
   grid.SelectionChanged += (s, e) => UpdateAdd();
  }

  public override void UpdateConnection(IOrganizationService newService, ConnectionDetail detail, string actionName, object parameter) {
   base.UpdateConnection(newService, detail, actionName, parameter);
   // An extra connection arrives here too, flagged with this action name. The base class adds it to
   // AdditionalConnectionDetails, which calls ConnectionDetailsUpdated, so only the side that asked changes.
   if (actionName == AdditionalOrganizationAction) return;
   // The main connection changed: both sides go back to it.
   generation++; sideA = new Side { Service = newService, Detail = detail, IsMain = true }; sideB = sideA;
   a.Items.Clear(); b.Items.Clear(); a.Text = b.Text = ""; InvalidateResults(); UpdateCaptions(); status.Text = "Connection changed. Click Load roles.";
  }

  const string AdditionalOrganizationAction = "AdditionalOrganization";

  // XrmToolBox calls this when an extra connection is added or removed.
  protected override void ConnectionDetailsUpdated(NotifyCollectionChangedEventArgs e) {
   if (e.Action == NotifyCollectionChangedAction.Add && e.NewItems != null && e.NewItems.Count > 0) {
    // A new connection goes to whichever side asked for it (B unless A's menu was used).
    bool forA = pendingForA; pendingForA = false;
    UseEnvironment(forA, (ConnectionDetail)e.NewItems[e.NewItems.Count - 1]);
   }
   else if (e.Action == NotifyCollectionChangedAction.Remove && e.OldItems != null) {
    foreach (ConnectionDetail d in e.OldItems) { if (!sideA.IsMain && sideA.Detail == d) UseEnvironment(true, null); if (!sideB.IsMain && sideB.Detail == d) UseEnvironment(false, null); }
   }
  }

  string MainName => ConnectionDetail?.ConnectionName ?? "current connection";
  void ShowEnvMenu(Control anchor, bool forA) {
   var menu = new ContextMenuStrip { Font = Base };
   var current = forA ? sideA : sideB;
   void Item(string text, ConnectionDetail d) { var i = (ToolStripMenuItem)menu.Items.Add(text, null, (s, e) => UseEnvironment(forA, d)); i.Checked = d == null ? current.IsMain : !current.IsMain && current.Detail == d; }
   Item($"Main connection ({MainName})", null);
   foreach (var d in AdditionalConnectionDetails) if (d != ConnectionDetail) Item(d.ConnectionName, d);
   menu.Items.Add(new ToolStripSeparator());
   menu.Items.Add("Connect to another environment…", null, (s, e) => { pendingForA = forA; AddAdditionalOrganization(); });
   menu.Show(anchor, new Point(0, anchor.Height));
  }

  // Points side A or B at an environment: null means the main connection.
  void UseEnvironment(bool forA, ConnectionDetail d) {
   var main = sideA.IsMain ? sideA : sideB.IsMain ? sideB : new Side { Service = Service, Detail = ConnectionDetail, IsMain = true };
   Side side;
   if (d == null || d == ConnectionDetail) side = main;
   else {
    var other = forA ? sideB : sideA;
    side = other.Detail == d ? other : new Side { Service = d.GetCrmServiceClient(), Detail = d };
   }
   if (forA) sideA = side; else sideB = side;
   generation++; InvalidateResults(); BindRoles(); UpdateCaptions();
   if (side.Roles.Count == 0 && side.Service != null && (sideA.Roles.Count > 0 || sideB.Roles.Count > 0)) LoadRoles();
   else status.Text = sideA == sideB ? $"A and B both use {sideA.Name}." : $"A uses {sideA.Name}; B uses {sideB.Name}.";
  }

  void Swap() {
   string ta = a.Text, tb = b.Text; var t = sideA; sideA = sideB; sideB = t;
   generation++; BindRoles(); a.Text = tb; b.Text = ta; InvalidateResults(); UpdateCaptions();
  }

  void BindRoles() { Fill(a, sideA.Roles, ""); Fill(b, sideB.Roles, ""); a.Text = b.Text = ""; }

  static void Fill(ComboBox c, List<RoleItem> roles, string filter) {
   var items = string.IsNullOrWhiteSpace(filter) ? roles : roles.Where(r => r.ToString().IndexOf(filter.Trim(), StringComparison.OrdinalIgnoreCase) >= 0).ToList();
   c.BeginUpdate(); c.Items.Clear(); c.Items.AddRange(items.Cast<object>().ToArray()); c.EndUpdate();
  }

  // Type-to-filter for the role pickers. The built-in ComboBox autocomplete stops working after its list
  // is replaced (as happens when a side loads from another environment), and it only matches the start
  // of a name. This matches anywhere, so "marketing" finds "RHS Marketing Manager".
  void WireFilter(ComboBox c, Func<Side> side) {
   c.TextUpdate += (s, e) => {
    var text = c.Text; var pos = c.SelectionStart;
    Fill(c, side().Roles, text);
    c.DroppedDown = c.Items.Count > 0;
    c.Text = text; c.SelectionStart = Math.Min(pos, text.Length); c.SelectionLength = 0;
    Cursor.Current = Cursors.Default; // opening the list hides the mouse pointer otherwise
   };
   // Show the full list again when the list is opened with nothing typed.
   c.DropDown += (s, e) => { if (string.IsNullOrWhiteSpace(c.Text) && c.Items.Count != side().Roles.Count) Fill(c, side().Roles, ""); };
  }

  void InvalidateResults() { if (results.Count == 0 && roleA == null) { RefreshGrid(); return; } results = new List<Result>(); roleA = roleB = null; UpdateHeaders(); UpdateTabs(); RefreshGrid(); }
  void SetBusy(bool v) { busy = v; load.Enabled = compare.Enabled = swap.Enabled = a.Enabled = b.Enabled = envA.Enabled = envB.Enabled = !v; exportBtn.Enabled = !v && results.Count > 0; UpdateAdd(); }

  void Run(string message, Func<object> work, Action<object> done) {
   if (busy) return; int g = generation; SetBusy(true); status.Text = message;
   WorkAsync(new WorkAsyncInfo { Message = message, Work = (w, e) => e.Result = work(), PostWorkCallBack = e => {
    SetBusy(false); if (g != generation) return;
    if (e.Error != null) { status.Text = "Something went wrong."; MessageBox.Show(e.Error.Message, "Security Role Compare", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
    try { done(e.Result); } catch (Exception ex) { status.Text = "Something went wrong."; MessageBox.Show(ex.Message, "Security Role Compare", MessageBoxButtons.OK, MessageBoxIcon.Error); }
   } });
  }

  public void LoadRoles() {
   if (sideA.Service == null && sideA.IsMain) { var m = new Side { Service = Service, Detail = ConnectionDetail, IsMain = true }; if (sideB == sideA) sideB = m; sideA = m; }
   if (sideB.Service == null && sideB.IsMain) sideB = sideA.IsMain ? sideA : new Side { Service = Service, Detail = ConnectionDetail, IsMain = true };
   var sa = sideA; var sb = sideB; if (sa.Service == null || sb.Service == null) return;
   Run("Loading roles…", () => Tuple.Create(RoleReader.ReadRoles(sa.Service), sa == sb ? null : RoleReader.ReadRoles(sb.Service)), o => {
    var t = (Tuple<List<RoleItem>, List<RoleItem>>)o; sa.Roles = t.Item1; sb.Roles = t.Item2 ?? t.Item1;
    BindRoles(); InvalidateResults(); UpdateCaptions();
    status.Text = sa == sb ? $"{sa.Roles.Count} roles loaded from {sa.Name}. Pick an old and a new role, then click Compare."
     : $"{sa.Roles.Count} roles from {sa.Name}, {sb.Roles.Count} from {sb.Name}. Pick an old and a new role, then click Compare.";
    a.Focus();
   });
  }

  RoleItem Find(ComboBox c, Side side) => c.SelectedItem as RoleItem ?? side.Roles.FirstOrDefault(r => string.Equals(r.ToString(), c.Text.Trim(), StringComparison.OrdinalIgnoreCase));

  void CompareRoles() {
   var sa = sideA; var sb = sideB; var ra = Find(a, sa); var rb = Find(b, sb);
   if (sa.Service == null || sb.Service == null) { MessageBox.Show("Connect to an environment first.", "Security Role Compare"); return; }
   if (ra == null || rb == null) { MessageBox.Show(sa.Roles.Count == 0 ? "Click Load roles first." : "Pick an old role (A) and a new role (B) from the lists.", "Security Role Compare"); return; }
   bool first = sa.Catalog == null || sb.Catalog == null;
   Run(first ? "Comparing roles (first run loads table metadata)…" : "Comparing roles…", () => CompareSides(sa, ra, sb, rb), o => { results = Unpack(o, sa, sb); roleA = ra; roleB = rb; UpdateHeaders(); UpdateTabs(); RefreshGrid(); });
  }

  // Across environments, name B's environment (for example "Missing in PREPROD").
  // In one environment the name wouldn't tell A and B apart, so say "new role".
  string BLabel => sideA == sideB ? "new role" : sideB.Name;
  string ChangeText(Result r) => r.Change == Same ? Same : r.Change.Substring(0, r.Change.Length - 1) + BLabel;
  // The level columns are headed with each role's name and environment, so it's clear which is which.
  void UpdateHeaders() {
   string Head(RoleItem r, Side side, string fallback) => r == null ? fallback : $"{r.Name} · {side.Name}";
   grid.Columns[4].HeaderText = Head(roleA, sideA, "Old role (A)");
   grid.Columns[5].HeaderText = Head(roleB, sideB, "New role (B)");
   grid.Columns[6].HeaderText = sideA == sideB ? "Change in new role" : $"Change in {sideB.Name}";
  }

  // Tab 0: A has, B lacks.  Tab 1: B has, A lacks.  Tab 2: all differences.  Tab 3: everything.
  int Tab => Array.FindIndex(tabs, t => t.Checked);
  static bool InTab(Result r, int tab) {
   switch (tab) { case 0: return r.Change == MissingB || r.Change == LowerB; case 1: return r.Change == OnlyB || r.Change == HigherB; case 2: return r.Change != Same; default: return true; }
  }
  void UpdateTabs() {
   string an = roleA?.Name ?? "old role", bn = roleB?.Name ?? "new role"; bool has = results.Count > 0;
   string N(int tab) => has ? $"  ({results.Count(r => InTab(r, tab)):N0})" : "";
   tabs[0].Text = "Missing from new role" + N(0); tip.SetToolTip(tabs[0], $"Privileges {an} has that {bn} is missing or has at a lower level");
   tabs[1].Text = "Extra in new role" + N(1); tip.SetToolTip(tabs[1], $"Privileges {bn} has that {an} is missing or has at a lower level");
   tabs[2].Text = "All differences" + N(2); tabs[3].Text = "Everything" + N(3);
  }

  List<Result> VisibleResults() => results.Where(r => InTab(r, Tab) && (string.IsNullOrWhiteSpace(search.Text) ||
   (r.Table + " " + r.LogicalName + " " + r.Privilege + " " + r.Operation + " " + ChangeText(r)).IndexOf(search.Text, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();

  void RefreshGrid() {
   var visible = VisibleResults();
   grid.DataSource = new BindingList<Result>(visible);
   if (results.Count == 0) empty.Text = sideA.Roles.Count == 0 && sideB.Roles.Count == 0 ? "Click Load roles to get started." : "Pick an old role (A) and a new role (B), then click Compare.";
   else if (visible.Count > 0) empty.Text = "";
   else if (!string.IsNullOrWhiteSpace(search.Text)) empty.Text = $"Nothing matches \"{search.Text}\".";
   else if (Tab == 0) empty.Text = $"✓  Nothing missing.\n\n{roleB?.Name} already has everything {roleA?.Name} has, at the same level or higher.";
   else if (Tab == 1) empty.Text = $"✓  Nothing extra.\n\n{roleB?.Name} has nothing beyond what {roleA?.Name} has.";
   else if (Tab == 2) empty.Text = "✓  The two roles are identical.";
   else empty.Text = "Neither role has any privileges.";
   empty.Visible = visible.Count == 0; grid.Visible = !empty.Visible; grid.ClearSelection();
   if (results.Count > 0) status.Text = $"Showing {visible.Count:N0} of {results.Count:N0} privileges";
   exportBtn.Enabled = !busy && results.Count > 0; UpdateAdd();
  }

  // Which rows "Add Roles" would act on, and which role it writes to.
  List<Result> AddCandidates(out bool toB, out bool selection) {
   toB = Tab != 1; selection = grid.SelectedRows.Count > 0;
   if (Tab > 1 || roleA == null) return new List<Result>();
   var src = selection ? grid.SelectedRows.Cast<DataGridViewRow>().Select(r => r.DataBoundItem as Result).Where(r => r != null) : VisibleResults();
   bool tb = toB;
   return src.Where(r => tb ? r.ADepth > r.BDepth : r.BDepth > r.ADepth).GroupBy(r => r.Privilege, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
  }

  void UpdateAdd() {
   var c = AddCandidates(out bool toB, out bool sel);
   add.Visible = Tab <= 1;
   add.Enabled = !busy && c.Count > 0;
   add.Text = c.Count == 0 ? "Add Roles" : sel ? $"Add Roles  ({c.Count:N0} selected)" : $"Add Roles  (all {c.Count:N0})";
   var target = (toB ? roleB?.Name ?? "the new role" : roleA?.Name ?? "the old role") + " in " + (toB ? sideB : sideA).Name;
   tip.SetToolTip(add, $"Grant these privileges to {target}. Click rows to pick specific ones; otherwise all rows shown are used.");
  }

  // Flags managed roles next to each picker, so it's clear before anything is changed.
  // Captions show each side's environment, and flag managed roles before anything is changed.
  void UpdateCaptions() {
   void Set(Label l, string title, Side side, RoleItem r) {
    var text = title + "  ·  " + side.Name.ToUpperInvariant();
    if (r != null && r.IsManaged) text += r.IsCustomizable ? "  ·  MANAGED (changes add an unmanaged layer)" : "  ·  MANAGED (locked, can't be changed)";
    l.Text = text; l.ForeColor = r != null && r.IsManaged ? Magenta : Muted;
   }
   Set(capA, "OLD ROLE (A)", sideA, Find(a, sideA)); Set(capB, "NEW ROLE (B)", sideB, Find(b, sideB));
  }

  void AddRoles() {
   var all = AddCandidates(out bool toB, out bool sel);
   if (all.Count == 0) return;
   var sa = sideA; var sb = sideB; var a0 = roleA; var b0 = roleB;
   var target = toB ? b0 : a0; var other = toB ? a0 : b0; var targetSide = toB ? sb : sa; var otherSide = toB ? sa : sb;
   if (targetSide.Service == null) return;
   if (target.IsManaged && !target.IsCustomizable) {
    MessageBox.Show($"{target.Name} is a managed role that its solution has locked (not customizable), so it can't be changed in {targetSide.Name}.\n\nChange it in the solution's source environment instead.", "Add Roles", MessageBoxButtons.OK, MessageBoxIcon.Stop);
    return;
   }
   // Across environments a privilege may not exist on the target side (its table isn't deployed there).
   var grants = all.Where(r => (toB ? r.BPrivilegeId : r.APrivilegeId) != null).ToList();
   var skipped = all.Where(r => (toB ? r.BPrivilegeId : r.APrivilegeId) == null).ToList();
   if (grants.Count == 0) {
    MessageBox.Show($"None of these privileges exist in {targetSide.Name}, so there's nothing that can be added there. Deploy the tables to that environment first.", "Add Roles", MessageBoxButtons.OK, MessageBoxIcon.Information);
    return;
   }
   var msg = $"Add {grants.Count:N0} privilege{(grants.Count == 1 ? "" : "s")} to:\n\n    {target.Name}\n    in {targetSide.Name}\n\n" +
    $"They'll be granted at the same level {other.Name} has{(sa == sb ? "" : $" in {otherSide.Name}")}. Nothing is removed. The change applies in {targetSide.Name} straight away, in every business unit.\n\n";
   if (skipped.Count > 0) msg += $"{skipped.Count:N0} privilege{(skipped.Count == 1 ? " doesn't" : "s don't")} exist in {targetSide.Name} and will be skipped, usually because the table isn't deployed there.\n\n";
   if (target.IsManaged) msg +=
    "⚠  This is a MANAGED role, installed by a solution.\n\n" +
    $"Changing it creates an UNMANAGED LAYER on top of the managed role in {targetSide.Name}. That layer:\n" +
    "  •  wins over the managed role, so future updates to this role from its solution won't take effect there\n" +
    "  •  stays until someone removes it (Solution layers → Remove active customizations)\n" +
    "  •  isn't carried to other environments unless you add the role to an unmanaged solution\n\n" +
    "If this role should be changed everywhere, change it in the solution's source environment instead.\n\n";
   msg += "Continue?";
   if (MessageBox.Show(msg, "Add Roles", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
   Run($"Adding {grants.Count:N0} privileges to {target.Name} in {targetSide.Name}…", () => {
    RoleReader.Grant(targetSide.Service, target.Id, grants.Select(r => Tuple.Create((toB ? r.BPrivilegeId : r.APrivilegeId).Value, toB ? r.ADepth : r.BDepth)));
    return CompareSides(sa, a0, sb, b0);
   }, o => {
    results = Unpack(o, sa, sb); UpdateTabs(); RefreshGrid();
    var names = new HashSet<string>(grants.Select(g => g.Privilege), StringComparer.OrdinalIgnoreCase);
    var left = results.Where(r => names.Contains(r.Privilege) && (toB ? r.ADepth > r.BDepth : r.BDepth > r.ADepth)).Select(r => r.Privilege).Distinct(StringComparer.OrdinalIgnoreCase).Count();
    var note = skipped.Count > 0 ? $"\n\n{skipped.Count:N0} skipped because they don't exist in {targetSide.Name}." : "";
    if (left == 0) MessageBox.Show($"Done. {grants.Count:N0} privileges added to {target.Name} in {targetSide.Name}.{note}", "Add Roles", MessageBoxButtons.OK, MessageBoxIcon.Information);
    else MessageBox.Show($"{left:N0} of {grants.Count:N0} privileges are still below {other.Name} after re-checking. They're still listed; check them in the role editor.{note}", "Add Roles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
   });
  }

  // Runs on the worker thread. Loads any missing catalogs and returns them with the rows so the UI thread can keep them.
  static CompareOutput CompareSides(Side sa, RoleItem ra, Side sb, RoleItem rb) {
   var ca = sa.Catalog ?? RoleReader.LoadCatalog(sa.Service);
   var cb = sa == sb ? ca : sb.Catalog ?? RoleReader.LoadCatalog(sb.Service);
   return new CompareOutput { A = ca, B = cb, Rows = RoleReader.Compare(sa.Service, ca, ra.Id, sb.Service, cb, rb.Id) };
  }
  // Runs on the UI thread. Run() drops results after any environment change, so the catalogs are safe to keep.
  static List<Result> Unpack(object o, Side sa, Side sb) { var c = (CompareOutput)o; sa.Catalog = c.A; sb.Catalog = c.B; return c.Rows; }

  static string Csv(string v) { v = v ?? ""; if (v.Length > 0 && "=+-@\t\r\n".Contains(v[0])) v = "'" + v; return "\"" + v.Replace("\"", "\"\"") + "\""; }
  void Save(bool full) {
   using (var dialog = new SaveFileDialog { Filter = "CSV file|*.csv", FileName = "RoleComparison.csv" }) {
    if (dialog.ShowDialog() != DialogResult.OK) return;
    try {
     using (var w = new StreamWriter(dialog.FileName, false, new UTF8Encoding(true))) {
      w.WriteLine("Old Role (A),A Environment,New Role (B),B Environment,Table,Logical Name,Operation,Privilege,Privilege ID,A Level,B Level,Change");
      foreach (var r in full ? results : VisibleResults())
       w.WriteLine(string.Join(",", new[] { roleA?.ToString(), sideA.Name, roleB?.ToString(), sideB.Name, r.Table, r.LogicalName, r.Operation, r.Privilege, r.PrivilegeId, r.A, r.B, ChangeText(r) }.Select(Csv)));
     }
    } catch (Exception ex) { MessageBox.Show(ex.Message, "Export failed"); }
   }
  }
 }

 public sealed class RoleItem { public Guid Id; public string Name, Unit; public bool Ambiguous, IsManaged, IsCustomizable = true; public override string ToString() => Ambiguous ? Name + " | " + Id : Name; }
 public sealed class Result {
  public string Table { get; set; } public string LogicalName { get; set; } public string Operation { get; set; } public string Privilege { get; set; }
  public string A { get; set; } public string B { get; set; } public string Change { get; set; } public string PrivilegeId { get; set; }
  public int ADepth { get; set; } public int BDepth { get; set; }
  // The privilege's ID in each environment; null when it doesn't exist there.
  public Guid? APrivilegeId { get; set; } public Guid? BPrivilegeId { get; set; }
 }

 internal sealed class Side {
  public IOrganizationService Service; public ConnectionDetail Detail;
  public List<RoleItem> Roles = new List<RoleItem>();
  // Privilege names and table metadata for this environment, loaded on first compare.
  public PrivilegeCatalog Catalog;
  // True for XrmToolBox's main connection; false for an extra connection added for comparison.
  public bool IsMain;
  public string Name => Detail?.ConnectionName ?? Detail?.OrganizationFriendlyName ?? "current connection";
 }

 internal sealed class CompareOutput { public PrivilegeCatalog A, B; public List<Result> Rows; }

 internal sealed class PrivilegeCatalog {
  public PrivilegeCatalog(Dictionary<Guid, string> names, Dictionary<Guid, List<Tuple<string, string, string>>> tables) {
   Names = names; Tables = tables;
   ByName = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
   foreach (var kv in names) if (kv.Value != null && !ByName.ContainsKey(kv.Value)) ByName[kv.Value] = kv.Key;
  }
  public Dictionary<Guid, string> Names { get; }
  public Dictionary<string, Guid> ByName { get; }
  public Dictionary<Guid, List<Tuple<string, string, string>>> Tables { get; }
 }

 internal static class RoleReader {
  static IEnumerable<Entity> Read(IOrganizationService service, QueryExpression q) {
   q.PageInfo = new PagingInfo { Count = 5000, PageNumber = 1 };
   while (true) { var page = service.RetrieveMultiple(q); foreach (var e in page.Entities) yield return e; if (!page.MoreRecords) yield break; q.PageInfo.PageNumber++; q.PageInfo.PagingCookie = page.PagingCookie; }
  }
  public static List<RoleItem> ReadRoles(IOrganizationService s) {
   var q = new QueryExpression("role") { ColumnSet = new ColumnSet("name", "businessunitid", "ismanaged", "iscustomizable") };
   q.Criteria.AddCondition("parentroleid", ConditionOperator.Null);
   q.AddOrder("name", OrderType.Ascending); q.AddOrder("roleid", OrderType.Ascending);
   var roles = Read(s, q).Select(e => new RoleItem { Id = e.Id, Name = e.GetAttributeValue<string>("name"), Unit = e.GetAttributeValue<EntityReference>("businessunitid")?.Name ?? e.GetAttributeValue<EntityReference>("businessunitid")?.Id.ToString() ?? "Unknown",
    IsManaged = e.GetAttributeValue<bool>("ismanaged"), IsCustomizable = e.GetAttributeValue<BooleanManagedProperty>("iscustomizable")?.Value ?? true }).ToList();
   foreach (var g in roles.GroupBy(r => r.Name, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1)) foreach (var r in g) r.Ambiguous = true;
   return roles;
  }
  static Dictionary<Guid, int> Depths(IOrganizationService s, Guid id) =>
   ((RetrieveRolePrivilegesRoleResponse)s.Execute(new RetrieveRolePrivilegesRoleRequest { RoleId = id })).RolePrivileges.GroupBy(p => p.PrivilegeId).ToDictionary(g => g.Key, g => g.Max(p => (int)p.Depth));
  static string Depth(int n) { switch (n) { case -1: return "None"; case 0: return "User (Basic)"; case 1: return "Business Unit (Local)"; case 2: return "Parent: Child BU (Deep)"; case 3: return "Organisation (Global)"; default: return "Unknown (" + n + ")"; } }
  public static void Grant(IOrganizationService s, Guid role, IEnumerable<Tuple<Guid, int>> items) {
   foreach (var chunk in items.Select((t, i) => new { t, i }).GroupBy(x => x.i / 200))
    s.Execute(new AddPrivilegesRoleRequest { RoleId = role, Privileges = chunk.Select(x => new RolePrivilege { PrivilegeId = x.t.Item1, Depth = (PrivilegeDepth)x.t.Item2 }).ToArray() });
  }
  public static PrivilegeCatalog LoadCatalog(IOrganizationService s) {
   var q = new QueryExpression("privilege") { ColumnSet = new ColumnSet("name") }; q.AddOrder("privilegeid", OrderType.Ascending);
   var names = Read(s, q).ToDictionary(e => e.Id, e => e.GetAttributeValue<string>("name"));
   var metadata = ((RetrieveAllEntitiesResponse)s.Execute(new RetrieveAllEntitiesRequest { EntityFilters = EntityFilters.Entity | EntityFilters.Privileges, RetrieveAsIfPublished = false })).EntityMetadata;
   var map = new Dictionary<Guid, List<Tuple<string, string, string>>>();
   foreach (var table in metadata) foreach (var p in table.Privileges ?? new SecurityPrivilegeMetadata[0]) {
    if (!map.ContainsKey(p.PrivilegeId)) map[p.PrivilegeId] = new List<Tuple<string, string, string>>();
    map[p.PrivilegeId].Add(Tuple.Create(table.DisplayName?.UserLocalizedLabel?.Label ?? table.LogicalName, table.LogicalName, p.PrivilegeType.ToString()));
   }
   return new PrivilegeCatalog(names, map);
  }
  // Privileges are matched by name, because IDs for custom tables can differ between environments.
  public static List<Result> Compare(IOrganizationService sa, PrivilegeCatalog ca, Guid a, IOrganizationService sb, PrivilegeCatalog cb, Guid b) {
   Dictionary<string, int> ByName(Dictionary<Guid, int> depths, PrivilegeCatalog c) {
    var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    foreach (var kv in depths) { var n = c.Names.TryGetValue(kv.Key, out var nm) && nm != null ? nm : kv.Key.ToString(); d[n] = d.TryGetValue(n, out var old) ? Math.Max(old, kv.Value) : kv.Value; }
    return d;
   }
   var da = ByName(Depths(sa, a), ca); var db = ByName(Depths(sb, b), cb);
   Guid? Id(PrivilegeCatalog c, string n) { if (c.ByName.TryGetValue(n, out var g)) return g; return Guid.TryParse(n, out g) && c.Names.ContainsKey(g) ? g : (Guid?)null; }
   var unmapped = new List<Tuple<string, string, string>> { Tuple.Create("Miscellaneous / unmapped", "", "") };
   var rows = new List<Result>();
   foreach (var name in da.Keys.Union(db.Keys, StringComparer.OrdinalIgnoreCase)) {
    int x = da.TryGetValue(name, out var dx) ? dx : -1, y = db.TryGetValue(name, out var dy) ? dy : -1;
    var ida = Id(ca, name); var idb = Id(cb, name);
    var mappings = ida != null && ca.Tables.TryGetValue(ida.Value, out var ma) ? ma : idb != null && cb.Tables.TryGetValue(idb.Value, out var mb) ? mb : unmapped;
    string Level(int n, Guid? id) => n < 0 && id == null ? "Not in this environment" : Depth(n);
    foreach (var m in mappings) rows.Add(new Result { Table = m.Item1, LogicalName = m.Item2, Operation = m.Item3, Privilege = name, PrivilegeId = (ida ?? idb)?.ToString() ?? "",
     APrivilegeId = ida, BPrivilegeId = idb, A = Level(x, ida), B = Level(y, idb), ADepth = x, BDepth = y,
     Change = x == y ? CompareControl.Same : x == -1 ? CompareControl.OnlyB : y == -1 ? CompareControl.MissingB : y > x ? CompareControl.HigherB : CompareControl.LowerB });
   }
   return rows.OrderBy(r => r.Table).ThenBy(r => r.Privilege).ToList();
  }
 }
}
