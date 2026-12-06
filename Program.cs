using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Text.Json;
using System.Drawing.Drawing2D;

namespace WolfBrowser;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new Browser());
    }
}

internal sealed record SavedPage(string Title, string Url, DateTimeOffset Time);

internal sealed class Browser : Form
{
    static readonly Color Ink = Color.FromArgb(17, 20, 22), PanelColor = Color.FromArgb(31, 35, 38), Green = Color.FromArgb(83, 252, 24);
    readonly string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PTGamingSK", "WOLF Browser");
    readonly TabControl tabs = new() { Dock = DockStyle.Fill, DrawMode = TabDrawMode.OwnerDrawFixed, SizeMode = TabSizeMode.Fixed, ItemSize = new Size(190, 32) };
    readonly TextBox address = new() { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 11), BorderStyle = BorderStyle.FixedSingle, BackColor = Color.FromArgb(42, 47, 50), ForeColor = Color.White };
    readonly Label status = new() { Dock = DockStyle.Bottom, Height = 25, ForeColor = Color.Silver, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(12, 0, 0, 0) };
    readonly Button back, forward, reload;
    readonly List<SavedPage> bookmarks, history;
    Task<CoreWebView2Environment>? environment;
    bool started;
    WebView2? Current => tabs.SelectedTab?.Controls.OfType<WebView2>().FirstOrDefault();

    public Browser()
    {
        Text = "WOLF Browser 1.0.0 | PTGamingSK"; MinimumSize = new Size(760, 500); Size = new Size(1280, 800);
        StartPosition = FormStartPosition.CenterScreen; BackColor = Ink; ForeColor = Color.White; Font = new Font("Segoe UI", 10);
        Directory.CreateDirectory(folder);
        bookmarks = Read("bookmarks.json"); history = Read("history.json");
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1, BackColor = Ink, Margin = Padding.Empty, Padding = Padding.Empty };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 49)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 25));
        Controls.Add(root);
        var header = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = PanelColor, WrapContents = false, Padding = new Padding(8, 2, 0, 0) };
        header.Controls.Add(new Label { Text = "WOLF BROWSER  /  PTGamingSK", ForeColor = Green, Font = new Font("Segoe UI", 12, FontStyle.Bold), AutoSize = true, Padding = new Padding(0, 5, 12, 0) });
        header.Controls.Add(Button("+ Karta", () => _ = AddTab(), 86)); header.Controls.Add(Button("Zavrieť kartu", CloseTab, 115));
        root.Controls.Add(header, 0, 0);
        var nav = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 9, RowCount = 1, BackColor = Ink, Padding = new Padding(6, 6, 6, 4) };
        foreach (int width in new[] { 40, 40, 40, 44 }) nav.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, width));
        nav.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (int width in new[] { 44, 44, 44, 44 }) nav.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, width));
        back = Button("←", () => { if (Current?.CoreWebView2?.CanGoBack == true) Current.CoreWebView2.GoBack(); });
        forward = Button("→", () => { if (Current?.CoreWebView2?.CanGoForward == true) Current.CoreWebView2.GoForward(); });
        reload = Button("⟳", () => Current?.CoreWebView2?.Reload());
        nav.Controls.Add(back, 0, 0); nav.Controls.Add(forward, 1, 0); nav.Controls.Add(reload, 2, 0); nav.Controls.Add(Button("⌂", Home), 3, 0);
        address.Margin = new Padding(5, 5, 5, 4); nav.Controls.Add(address, 4, 0); nav.Controls.Add(Button("→", Go), 5, 0);
        nav.Controls.Add(Button("☆", Bookmark), 6, 0); nav.Controls.Add(Button("↓", () => Current?.CoreWebView2?.OpenDefaultDownloadDialog()), 7, 0); nav.Controls.Add(Button("☰", ShowMenu), 8, 0);
        address.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Go(); } };
        root.Controls.Add(nav, 0, 1); root.Controls.Add(tabs, 0, 2); root.Controls.Add(status, 0, 3);
        tabs.DrawItem += (_, e) => { var rect = e.Bounds; bool selected = e.Index == tabs.SelectedIndex; using var bg = new SolidBrush(selected ? PanelColor : Ink); e.Graphics.FillRectangle(bg, rect); if (selected) { using var pen = new Pen(Green, 3); e.Graphics.DrawLine(pen, rect.Left, rect.Bottom - 2, rect.Right, rect.Bottom - 2); } TextRenderer.DrawText(e.Graphics, tabs.TabPages[e.Index].Text, Font, Rectangle.Inflate(rect, -8, -3), selected ? Green : Color.White, TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine); };
        tabs.SelectedIndexChanged += (_, _) => RefreshNav();
        Shown += async (_, _) => { if (!started) { started = true; await AddTab(); } };
    }

    Button Button(string label, Action action, int width = 40)
    {
        var b = new Button { Text = label, Width = width, Height = 30, FlatStyle = FlatStyle.Flat, BackColor = PanelColor, ForeColor = Green, Margin = new Padding(2), TabStop = false };
        b.FlatAppearance.BorderSize = 0; b.Click += (_, _) => action(); return b;
    }
    async Task AddTab(string? url = null)
    {
        var page = new TabPage("Nová karta") { BackColor = Ink, Padding = Padding.Empty };
        var web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Ink };
        page.Controls.Add(web); tabs.TabPages.Add(page); tabs.SelectedTab = page;
        try
        {
            environment ??= CoreWebView2Environment.CreateAsync(userDataFolder: Path.Combine(folder, "WebView2"));
            await web.EnsureCoreWebView2Async(await environment);
            if (web.IsDisposed) return;
            var core = web.CoreWebView2;
            core.Settings.IsWebMessageEnabled = false; core.Settings.AreHostObjectsAllowed = false;
            core.NavigationStarting += (_, e) => { if (!Allowed(e.Uri) && e.Uri != "about:blank") { e.Cancel = true; status.Text = "Nepodporovaný typ adresy bol zablokovaný."; } };
            core.NewWindowRequested += (_, e) => { e.Handled = true; if (Allowed(e.Uri)) BeginInvoke(new Action(() => _ = AddTab(e.Uri))); };
            core.DocumentTitleChanged += (_, _) => { if (!page.IsDisposed) { page.Text = string.IsNullOrWhiteSpace(core.DocumentTitle) ? "Nová karta" : core.DocumentTitle; tabs.Invalidate(); } };
            core.SourceChanged += (_, _) => { if (Current == web) RefreshNav(); };
            core.HistoryChanged += (_, _) => { if (Current == web) RefreshNav(); };
            core.NavigationCompleted += (_, e) => { if (Current == web) { RefreshNav(); status.Text = e.IsSuccess ? "Pripravené" : "Stránku sa nepodarilo načítať: " + e.WebErrorStatus; } if (e.IsSuccess && Allowed(core.Source)) { history.Insert(0, new SavedPage(core.DocumentTitle, core.Source, DateTimeOffset.Now)); if (history.Count > 2000) history.RemoveRange(2000, history.Count - 2000); Save("history.json", history); } };
            if (url != null && Allowed(url)) core.Navigate(url); else ShowHome(web);
            RefreshNav();
        }
        catch (Exception ex) { if (!page.IsDisposed) { status.Text = "Chyba inicializácie WebView2"; MessageBox.Show(this, "Nepodarilo sa spustiť WebView2. Skontroluj Microsoft Edge WebView2 Runtime.\n\n" + ex.Message, "WOLF Browser", MessageBoxButtons.OK, MessageBoxIcon.Error); } }
    }
    static bool Allowed(string? s) => Uri.TryCreate(s, UriKind.Absolute, out var u) && (u.Scheme == "https" || u.Scheme == "http") && !string.IsNullOrEmpty(u.Host);
    void Go()
    {
        var core = Current?.CoreWebView2; if (core == null) return;
        string input = address.Text.Trim(); if (input.Length == 0) { Home(); return; }
        string dest = Allowed(input) ? input : !input.Any(char.IsWhiteSpace) && (input.Contains('.') || input.StartsWith("localhost", StringComparison.OrdinalIgnoreCase)) && Allowed("https://" + input) ? "https://" + input : "https://www.google.com/search?q=" + Uri.EscapeDataString(input);
        try { core.Navigate(dest); } catch (Exception e) { status.Text = "Chyba adresy: " + e.Message; }
    }
    void RefreshNav()
    {
        var core = Current?.CoreWebView2; address.Text = Allowed(core?.Source) ? core!.Source : ""; back.Enabled = core?.CanGoBack == true; forward.Enabled = core?.CanGoForward == true; reload.Enabled = core != null;
    }
    void Home() { if (Current?.CoreWebView2 != null) ShowHome(Current); }
    void CloseTab() { var page = tabs.SelectedTab; if (page == null) return; tabs.TabPages.Remove(page); page.Dispose(); if (tabs.TabCount == 0) _ = AddTab(); }
    void Bookmark() { var core = Current?.CoreWebView2; if (core == null || !Allowed(core.Source)) return; if (bookmarks.Any(x => x.Url == core.Source)) { status.Text = "Táto stránka už je v záložkách."; return; } bookmarks.Insert(0, new SavedPage(core.DocumentTitle, core.Source, DateTimeOffset.Now)); Save("bookmarks.json", bookmarks); status.Text = "Záložka uložená."; }
    List<SavedPage> Read(string name) { try { return JsonSerializer.Deserialize<List<SavedPage>>(File.ReadAllText(Path.Combine(folder, name))) ?? new(); } catch { return new(); } }
    void Save(string name, List<SavedPage> pages) { try { var file = Path.Combine(folder, name); File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(pages)); File.Move(file + ".tmp", file, true); } catch (Exception ex) { status.Text = "Uloženie zlyhalo: " + ex.Message; } }
    void ShowMenu()
    {
        var menu = new ContextMenuStrip(); menu.Items.Add("Záložky", null, (_, _) => ShowPages(bookmarks, "Záložky", "bookmarks.json")); menu.Items.Add("História", null, (_, _) => ShowPages(history, "História", "history.json"));
        menu.Items.Add("Vymazať históriu aplikácie", null, (_, _) => { if (MessageBox.Show(this, "Vymazať zoznam navštívených stránok v aplikácii? Cookies a cache zostanú.", "História", MessageBoxButtons.YesNo) == DialogResult.Yes) { history.Clear(); Save("history.json", history); } });
        menu.Items.Add("O prehliadači", null, (_, _) => MessageBox.Show(this, "WOLF Browser 1.0.0 — testovacia verzia\nPTGamingSK WOLF EDITION\nJadro: Microsoft Edge WebView2\nhttps://ptgamingsk.github.io/", "O aplikácii")); menu.Closed += (_, _) => menu.Dispose(); menu.Show(Cursor.Position);
    }
    void ShowPages(List<SavedPage> pages, string title, string file)
    {
        using var form = new Form { Text = title, Size = new Size(760, 450), StartPosition = FormStartPosition.CenterParent, BackColor = Ink, ForeColor = Color.White };
        var list = new ListBox { Dock = DockStyle.Fill, BackColor = PanelColor, ForeColor = Color.White, HorizontalScrollbar = true };
        void Fill() { list.Items.Clear(); foreach (var p in pages) list.Items.Add($"{p.Title}  |  {p.Url}"); }
        void Open() { if (list.SelectedIndex >= 0) { string url = pages[list.SelectedIndex].Url; form.Close(); _ = AddTab(url); } }
        var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42 }; bar.Controls.Add(Button("Otvoriť", Open, 100)); bar.Controls.Add(Button("Odstrániť", () => { if (list.SelectedIndex >= 0) { pages.RemoveAt(list.SelectedIndex); Save(file, pages); Fill(); } }, 110));
        list.DoubleClick += (_, _) => Open(); form.Controls.Add(list); form.Controls.Add(bar); Fill(); form.ShowDialog(this);
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData) { case Keys.Control | Keys.T: _ = AddTab(); return true; case Keys.Control | Keys.W: CloseTab(); return true; case Keys.Control | Keys.L: address.Focus(); address.SelectAll(); return true; case Keys.Control | Keys.D: Bookmark(); return true; case Keys.F5: Current?.CoreWebView2?.Reload(); return true; default: return base.ProcessCmdKey(ref msg, keyData); }
    }
    static void ShowHome(WebView2 web) => web.CoreWebView2.NavigateToString("""
<!doctype html><html lang="sk"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; form-action https://www.google.com; base-uri 'none'"><title>Nová karta | WOLF Browser</title><style>
*{box-sizing:border-box}body{margin:0;color:#e8eded;background:radial-gradient(ellipse at 50% 25%,#21352b,#101416 65%);font:16px 'Segoe UI',sans-serif;min-height:100vh;display:grid;place-items:center}main{width:min(720px,92vw);text-align:center;padding:35px 20px}svg{width:128px;filter:drop-shadow(0 0 16px #53fc1855)}h1{font-size:clamp(34px,6vw,65px);letter-spacing:3px;color:#53fc18;margin:18px 0 0}p{color:#aab8b4;letter-spacing:2px}form{display:flex;margin:38px auto 26px;background:#222b2c;border:1px solid #536a58;border-radius:28px;padding:7px;max-width:620px}input{flex:1;min-width:0;background:transparent;color:white;border:0;padding:12px 15px;font:inherit;outline:none}button{background:#53fc18;color:#10200c;border:0;border-radius:24px;padding:10px 22px;font-weight:bold;cursor:pointer}.links{display:grid;grid-template-columns:repeat(auto-fit,minmax(120px,1fr));gap:12px}a{color:#e5eee7;text-decoration:none;background:#232c2b;border:1px solid #3a5141;border-radius:15px;padding:22px 9px}a:hover{border-color:#53fc18;color:#53fc18}small{display:block;color:#aab8b4;margin-top:45px;letter-spacing:2px}</style></head><body><main>
<svg viewBox="0 0 200 170" aria-label="Vlčí znak"><path d="M100 32 25 8 39 76 20 64 44 123 100 165 156 123 180 64 161 76 175 8Z" fill="#27342f" stroke="#53fc18" stroke-width="3"/><path d="M40 75 90 97 70 109ZM160 75 110 97 130 109Z" fill="#53fc18"/><path d="M100 55 78 129 100 152 122 129Z" fill="#45534d"/><path d="M86 126 114 126 100 140Z" fill="#101416"/></svg>
<h1>WOLF BROWSER</h1><p>PTGamingSK • WOLF EDITION</p><form action="https://www.google.com/search" method="get"><input name="q" placeholder="Vyhľadaj na internete…" aria-label="Vyhľadávanie" required><button>Hľadať</button></form><div class="links"><a href="https://www.google.com/">Google</a><a href="https://www.youtube.com/">YouTube</a><a href="https://kick.com/ptgamingsk">Kick</a><a href="https://ptgamingsk.github.io/">PTGamingSK</a></div><small>WOLF BROWSER 1.0.0 • TESTOVACIA VERZIA</small></main></body></html>
""");
}
