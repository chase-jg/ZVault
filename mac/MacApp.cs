using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using H = Avalonia.Layout.HorizontalAlignment;
using V = Avalonia.Layout.VerticalAlignment;

public class MacApp : Application
{
    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Light;
        Styles.Add(new FluentTheme());
    }
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;
            desktop.MainWindow = new Vault();
        }
        base.OnFrameworkInitializationCompleted();
    }
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--self-test") return Vault.SelfTest();
        using var instance = new Mutex(true, "ZVaultPortableDesktop", out bool first);
        if (!first) return 1;
        return AppBuilder.Configure<MacApp>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
    }
}

partial class Vault : Window
{
    static readonly IBrush Ink = Brush.Parse("#201D3B"), Muted = Brush.Parse("#676581"),
        Purple = Brush.Parse("#6042DC"), Soft = Brush.Parse("#EEEAFE");
    static Bitmap Asset(string name)
    {
        using var file = typeof(Vault).Assembly.GetManifestResourceStream(name);
        return new Bitmap(file);
    }
    readonly Bitmap cover = Asset("cover.png"), logo = Asset("logo.png");
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(350) };
    TextBlock status = Text(""), digits, remaining;
    TextBox search;
    Action mask;
    long hideAt, copiedChange = -1;
    int session;
    bool onlyTotp;
    readonly HashSet<int> picked = new();
    static TextBlock Text(string s, int size = 14, IBrush color = null, bool bold = false) => new()
    {
        Text = s,
        FontSize = size,
        Foreground = color ?? Ink,
        FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
        TextTrimming = TextTrimming.CharacterEllipsis,
        VerticalAlignment = V.Center
    };
    static StackPanel Stack(params Control[] children)
    {
        var panel = new StackPanel { Spacing = 13 };
        foreach (var c in children) if (c != null) panel.Children.Add(c);
        return panel;
    }
    static Grid GridOf(string widths, params Control[] children)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions(widths) };
        for (int i = 0; i < children.Length; i++)
        {
            var c = children[i]; if (c == null) continue;
            Grid.SetColumn(c, i); g.Children.Add(c);
        }
        return g;
    }
    static Border Card(Control c, IBrush bg = null, int pad = 22) => new()
    {
        Child = c,
        Padding = new Thickness(pad),
        CornerRadius = new CornerRadius(17),
        Background = bg ?? Brushes.White
    };
    static TextBox Field(string hint, bool secret = false, string value = "") => new()
    {
        Watermark = hint,
        PasswordChar = secret ? '●' : '\0',
        Text = value,
        Height = 42,
        IsUndoEnabled = !secret,
        VerticalContentAlignment = V.Center,
        CornerRadius = new CornerRadius(9)
    };
    static ComboBox Choice(IEnumerable<string> list, int index) => new()
    {
        ItemsSource = list.ToList(),
        SelectedIndex = index,
        HorizontalAlignment = H.Stretch,
        Height = 40
    };
    Button Btn(string title, Action click, bool primary = false)
    {
        var b = new Button
        {
            Content = title,
            HorizontalAlignment = H.Stretch,
            HorizontalContentAlignment = H.Center,
            Padding = new Thickness(13, 9),
            CornerRadius = new CornerRadius(9),
            BorderThickness = new Thickness(0),
            Background = primary ? Purple : Soft,
            Foreground = primary ? Brushes.White : Purple
        };
        b.Click += (_, _) => Run(click); return b;
    }
    void Run(Action action)
    {
        try { action(); }
        catch (CryptographicException) { Message("主密码不正确，或文件已损坏。"); }
        catch (InvalidDataException) { Message("请选择有效的 .zvault 文件。"); }
        catch (Exception) { Message("操作未完成。请检查文件、输入内容和目录权限。"); }
    }
    void Message(string text) { status.Text = text; }
    Control Brand() => GridOf("36,10,*", new Image { Source = logo, Width = 36, Height = 36 }, null, Text("ZVault", 22, Ink, true));
    void Page(Control body)
    {
        mask?.Invoke(); mask = null; digits = remaining = null; search = null;
        status = Text("", 13, Muted); status.Margin = new Thickness(20, 4, 20, 9);
        var g = new Grid { RowDefinitions = new RowDefinitions("*,Auto") }; g.Children.Add(body);
        Grid.SetRow(status, 1); g.Children.Add(status); Content = g;
    }
    Control Center(Control child, int width = 460)
    {
        var card = Card(child); card.MaxWidth = width; card.VerticalAlignment = V.Center; card.Margin = new Thickness(24);
        return new ScrollViewer { Content = card, VerticalContentAlignment = V.Center };
    }
    public Vault()
    {
        Title = "ZVault · 本地密码库"; Width = 1040; Height = 700; MinWidth = 875; MinHeight = 535;
        Background = Brush.Parse("#F5F5FC"); WindowStartupLocation = WindowStartupLocation.CenterScreen;
        AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            Touch();
            if (key == null || !e.KeyModifiers.HasFlag(KeyModifiers.Meta)) return;
            if (e.Key == Key.L) LockVault(); else if (e.Key == Key.K) search?.Focus(); else return;
            e.Handled = true;
        }, RoutingStrategies.Tunnel);
        AddHandler(InputElement.PointerPressedEvent, (_, _) => Touch(), RoutingStrategies.Tunnel);
        AddHandler(InputElement.PointerWheelChangedEvent, (_, _) => Touch(), RoutingStrategies.Tunnel);
        Deactivated += (_, _) => mask?.Invoke();
        Activated += (_, _) => Tick();
        Closed += (_, _) => { timer.Stop(); Wipe(); };
        timer.Tick += (_, _) => Tick(); timer.Start(); Gate();
    }
    void Touch() => last = Environment.TickCount64;
    void Tick()
    {
        Expire(false);
        if (key == null) return;
        if (Environment.TickCount64 - last >= 300000) { LockVault(); return; }
        if (Environment.TickCount64 >= hideAt) mask?.Invoke();
        if (digits != null && selected != null && selected[2] != "")
        {
            var t = Now; var code = Otp(selected[2], t);
            digits.Text = code[..3] + " " + code[3..]; remaining.Text = $"{30 - t % 30} 秒后刷新";
        }
    }
    void LockVault()
    {
        session++; Wipe(); picked.Clear(); onlyTotp = false; Gate();
    }
    // Observe the change counter only. Never read another application's clipboard contents.
    const string Obj = "/usr/lib/libobjc.A.dylib";
    [DllImport(Obj)] static extern IntPtr objc_getClass(string name);
    [DllImport(Obj)] static extern IntPtr sel_registerName(string name);
    [DllImport(Obj)] static extern IntPtr objc_msgSend(IntPtr receiver, IntPtr selector);
    static long ChangeCount()
    {
        var board = objc_msgSend(objc_getClass("NSPasteboard"), sel_registerName("generalPasteboard"));
        return objc_msgSend(board, sel_registerName("changeCount")).ToInt64();
    }
    async void Copy(string s)
    {
        if (Clipboard == null || key == null) return;
        int revision = session;
        try
        {
            await Clipboard.SetTextAsync(s);
            if (OperatingSystem.IsMacOS()) copiedChange = ChangeCount();
            until = Environment.TickCount64 + 30000;
            if (revision != session) Expire(true); else Message("已复制。请留意系统剪贴板和跨设备接力设置。");
        }
        catch { Message("无法使用剪贴板。"); }
    }
    async void Expire(bool force)
    {
        if (copiedChange < 0 || (!force && Environment.TickCount64 < until)) return;
        long before = copiedChange; copiedChange = -1;
        try { if (Clipboard != null && ChangeCount() == before) await Clipboard.ClearAsync(); } catch { }
    }
    async void Import()
    {
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "导入加密副本",
                AllowMultiple = false,
                FileTypeFilter = new[] { new FilePickerFileType("ZVault") { Patterns = new[] { "*.zvault" } } }
            });
            if (files.Count == 0) return;
            using var stream = await files[0].OpenReadAsync();
            using var buffer = new MemoryStream(); await stream.CopyToAsync(buffer);
            if (key == null) Gate(buffer.ToArray());
        }
        catch { Message("无法打开文件。"); }
    }
    void Gate(byte[] imported = null)
    {
        bool exists = File.Exists(path), create = !exists && imported == null;
        var pw = Field("输入主密码", true); var again = Field("再次输入主密码", true);
        void Unlock()
        {
            if (string.IsNullOrEmpty(pw.Text)) { Message("请输入主密码。"); return; }
            if (create && (!Valid(pw.Text) || again.Text != pw.Text)) { Message("密码规则不符或两次输入不一致。"); return; }
            var b = exists ? File.ReadAllBytes(path) : imported;
            if (b != null && !Known(b)) throw new InvalidDataException();
            var s = b == null ? RandomNumberGenerator.GetBytes(16) : b[4..20]; var k = Derive(pw.Text, s);
            try
            {
                var a = create ? new Contents(new(), new()) : Open(b, k);
                key = k; salt = s; if (exists) { rows = a.Accounts; groups = a.Groups; raw = b; } else Save(a.Accounts, a.Groups);
            }
            catch { CryptographicOperations.ZeroMemory(k); key = null; throw; }
            pw.Text = again.Text = ""; Touch(); Home();
        }
        var button = Btn(create ? "创建密码库" : exists ? "解锁" : "导入并解锁", Unlock, true); button.IsDefault = true;
        var form = Stack(Brand(), Text(create ? "创建本地密码库" : exists ? "解锁密码库" : "导入密码库", 26, Ink, true),
            Text(create ? "至少 10 位，大写、小写、数字和符号任选三类。" : "输入密码库的主密码。", 13, Muted), pw, create ? again : null, button,
            exists ? null : imported == null ? Btn("导入已有密码库", Import) : Btn("返回新建", () => Gate()), Text("忘记主密码无法恢复，请保留加密备份。", 13, Muted));
        Page(GridOf("42*,58*", new Image { Source = cover, Stretch = Stretch.UniformToFill, ClipToBounds = true }, Center(form, 425)));
    }
    static string Group(string[] a) => GroupOf(a) == "" ? "未分组" : GroupOf(a);
    static string[] SetGroup(string[] a, string group) => group == "" ? a[..3] : new[] { a[0], a[1], a[2], group };
    void Home()
    {
        picked.Clear(); filterGroup = null; onlyTotp = false;
        var find = Field("搜索账号   ⌘K"); var source = Choice(new[] { "全部账号", "未分组" }.Concat(groups), 0);
        var otp = new CheckBox { Content = "仅看 2FA" }; var list = new ListBox { BorderThickness = new Thickness(0), Background = Brushes.Transparent };
        var right = new ContentControl { VerticalContentAlignment = V.Center, HorizontalContentAlignment = H.Stretch, Margin = new Thickness(25) };
        void Detail(string[] a)
        {
            mask?.Invoke(); mask = null; digits = remaining = null; selected = a;
            if (a == null) { right.Content = Center(Stack(Text("没有匹配的账号", 21, Ink, true), Btn("添加账号", () => Edit(null), true))); return; }
            var pw = Field("", true, a[1]); pw.IsReadOnly = true;
            var reveal = Btn("显示", () => { }, false);
            mask = () => { pw.RevealPassword = false; reveal.Content = "显示"; };
            reveal.Click += (_, _) => { pw.RevealPassword = !pw.RevealPassword; reveal.Content = pw.RevealPassword ? "隐藏" : "显示"; hideAt = Environment.TickCount64 + 12000; };
            var credentials = Card(Stack(Text("账号", 13, Muted), GridOf("*,Auto", Text(a[0], 17, Ink, true), Btn("复制账号", () => Copy(a[0]))),
                Text("密码", 13, Muted), GridOf("*,8,Auto,8,Auto", pw, null, reveal, null, Btn("复制密码", () => Copy(a[1])))));
            Control codes;
            if (a[2] != "")
            {
                digits = Text("", 33, Purple, true); remaining = Text("", 13, Muted);
                codes = Card(Stack(GridOf("*,Auto", Text("动态验证码", 16, Ink, true), remaining), GridOf("*,Auto", digits, Btn("复制验证码", () => Copy(Otp(a[2], Now)), true))), Soft);
                Tick();
            }
            else codes = Card(GridOf("*,Auto", Text("未设置动态验证码", 14, Muted), Btn("添加密钥", () => Edit(a))));
            right.Content = new ScrollViewer { Content = Stack(GridOf("*,Auto", Text(Group(a), 21, Ink, true), Btn("编辑账号", () => Edit(a))), credentials, codes, Text("闲置 5 分钟自动锁定    ·    ⌘L 立即锁定", 13, Muted)) };
        }
        void Refresh()
        {
            filterGroup = source.SelectedIndex == 0 ? null : source.SelectedIndex == 1 ? "" : groups[source.SelectedIndex - 2];
            onlyTotp = otp.IsChecked == true;
            var visible = rows.Where(a => (filterGroup == null || GroupOf(a) == filterGroup) && (!onlyTotp || a[2] != "") && a[0].Contains(find.Text ?? "", StringComparison.OrdinalIgnoreCase)).ToList();
            var current = selected;
            list.ItemsSource = visible.Select(a => new ListBoxItem { Content = Stack(Text(a[0], 14, Ink, true), Text(Group(a) + (a[2] != "" ? "    ·    2FA" : ""), 12, Muted)), Tag = a }).ToList();
            if (visible.Count == 0) Detail(null); else list.SelectedIndex = Math.Max(0, visible.IndexOf(current));
        }
        find.TextChanged += (_, _) => Refresh(); source.SelectionChanged += (_, _) => Refresh(); otp.IsCheckedChanged += (_, _) => Refresh();
        list.SelectionChanged += (_, _) => Detail((list.SelectedItem as ListBoxItem)?.Tag as string[]);
        var sidebar = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        sidebar.Children.Add(Stack(GridOf("*,Auto", Brand(), Btn("锁定", LockVault)), GridOf("*,8,*", Btn("添加账号", () => Edit(null), true), null, Btn("批量分组", Batch)), find, GridOf("*,8,Auto", source, null, Btn("分组", Manage)), otp));
        Grid.SetRow(list, 1); sidebar.Children.Add(list);
        var bottom = GridOf("*,8,*", Btn("加密备份", Backup), null, Btn("改主密码", ChangePassword)); Grid.SetRow(bottom, 2); sidebar.Children.Add(bottom);
        Page(GridOf("330,*", Card(sidebar), right)); search = find; Refresh();
    }

    void Backup()
    {
        var folder = Path.Combine(Path.GetDirectoryName(dir), "Backups"); Directory.CreateDirectory(folder);
        File.Copy(path, Path.Combine(folder, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".zvault"));
        Message("已保存到 ~/Library/Application Support/ZVault/Backups");
    }
    void ChangePassword()
    {
        var old = Field("当前主密码", true); var pw = Field("新的主密码", true); var check = Field("确认新的主密码", true);
        Page(Center(Stack(Text("修改主密码", 22, Ink, true), old, pw, check, Text("至少 10 位，大写、小写、数字和符号任选三类。", 13, Muted),
        Btn("保存", () =>
        {
            if (!Valid(pw.Text ?? "") || pw.Text != check.Text) { Message("请核对新密码。"); return; }
            var verify = Derive(old.Text ?? "", salt); bool valid = CryptographicOperations.FixedTimeEquals(verify, key);
            CryptographicOperations.ZeroMemory(verify); if (!valid) { Message("当前主密码不正确。"); return; }
            var prev = key; var s = salt; var next = RandomNumberGenerator.GetBytes(16);
            key = Derive(pw.Text, next); salt = next;
            try { Save(rows); } catch { CryptographicOperations.ZeroMemory(key); key = prev; salt = s; throw; }
            CryptographicOperations.ZeroMemory(prev); Home(); Message("主密码已更新，旧备份仍使用原密码。");
        }, true), Btn("取消", Home))));
    }
    void Edit(string[] before)
    {
        var login = Field("账号", false, before?[0] ?? ""); var pw = Field("密码", true, before?[1] ?? ""); var seed = Field("Base32 密钥（可选）", true);
        var clear = new CheckBox { Content = "移除原有 2FA 密钥", IsVisible = before != null && before[2] != "" };
        clear.IsCheckedChanged += (_, _) => seed.IsEnabled = clear.IsChecked != true;
        var group = Choice(new[] { "未分组" }.Concat(groups), groups.IndexOf(before == null ? filterGroup : GroupOf(before)) + 1);
        var show = new CheckBox { Content = "显示密码" }; show.IsCheckedChanged += (_, _) => pw.RevealPassword = show.IsChecked == true;
        Page(Center(Stack(Text(before == null ? "添加账号" : "编辑账号", 23, Ink, true), Text("账号"), login, group, Text("密码"), pw, show,
        Text("2FA 密钥 · 留空保留原密钥", 13, Muted), seed, clear, Btn("保存", () =>
        {
            string user = login.Text?.Trim(), pass = pw.Text, s = seed.Text?.Trim() ?? "";
            if (string.IsNullOrEmpty(user) || string.IsNullOrEmpty(pass)) { Message("账号和密码不能为空。"); return; }
            if (clear.IsChecked == true) s = ""; else if (s == "" && before != null) s = before[2];
            if (s != "") try { Otp(s, Now); } catch { Message("请检查 Base32 密钥。"); return; }
            var a = SetGroup(new[] { user, pass, s }, group.SelectedIndex <= 0 ? "" : groups[group.SelectedIndex - 1]);
            var data = rows.ToList(); if (before == null) data.Add(a); else data[rows.IndexOf(before)] = a;
            Save(data); selected = a; Home();
        }, true), Btn("取消", Home), before == null ? null : Btn("删除账号", () => Confirm("删除这个账号及其密码和密钥？", () => { Save(rows.Where(a => a != before).ToList()); Home(); })))));
    }
    void Confirm(string text, Action action) => Page(Center(Stack(Text(text, 16, Ink, true), Btn("取消", Home), Btn("确认删除", action, true))));
    bool GroupValid(string n, string previous = null)
    {
        if (!AllowedName(n) || groups.Any(g => g != previous && string.Equals(n, g, StringComparison.OrdinalIgnoreCase))) { Message("请使用 1 至 40 个字符的独立分组名，避开系统分组名。"); return false; }
        return true;
    }
    void Manage()
    {
        var fresh = Field("新分组名");
        var panel = Stack(Text("账号分组", 22, Ink, true), GridOf("*,8,Auto", fresh, null, Btn("新建", () =>
        {
            string n = fresh.Text?.Trim(); if (!GroupValid(n)) return; Save(rows, groups.Append(n).ToList()); Manage();
        }, true)));
        foreach (var g in groups)
        {
            var field = Field("名称", false, g);
            panel.Children.Add(GridOf("*,8,Auto,8,Auto", field, null, Btn("重命名", () =>
            {
                var n = field.Text?.Trim(); if (!GroupValid(n, g)) return; Regroup(g, n);
            }), null, Btn("删除", () => Confirm("删除分组？组内账号将移至未分组。", () => Regroup(g, "")))));
        }
        panel.Children.Add(Btn("返回账号", Home)); Page(Center(panel, 550));
    }
    void Regroup(string old, string dest)
    {
        var names = groups.ToList(); if (dest == "") names.Remove(old); else names[names.IndexOf(old)] = dest;
        Save(rows.Select(a => GroupOf(a) == old ? SetGroup(a, dest) : a).ToList(), names); Manage();
    }
    void Batch()
    {
        picked.Clear();
        var moves = new Dictionary<int, string>();
        var names = groups.ToList(); var history = new Stack<Dictionary<int, string>>();
        var searchBox = Field("搜索账号"); searchBox.Text = search?.Text ?? "";
        var source = Choice(new[] { "全部账号", "未分组" }.Concat(groups), filterGroup == null ? 0 : groups.IndexOf(filterGroup) + 2);
        var dest = Choice(new[] { "未分组" }.Concat(names), 0); var fresh = Field("或输入新分组名");
        var accounts = Stack(); var count = Text(""); var review = new CheckBox { Content = "只看待保存" }; var require2 = new CheckBox { Content = "仅看 2FA", IsChecked = onlyTotp };
        var shown = new List<int>();
        void Counts() { count.Text = $"已选 {picked.Count} 项，待保存 {moves.Count} 项"; }
        void Refresh()
        {
            shown.Clear(); accounts.Children.Clear(); Counts();
            for (int i = 0; i < rows.Count; i++)
            {
                int j = i; var a = rows[j];
                if (review.IsChecked == true) { if (!moves.ContainsKey(j)) continue; }
                else if (!a[0].Contains(searchBox.Text ?? "", StringComparison.OrdinalIgnoreCase) || (require2.IsChecked == true && a[2] == "") ||
                    (source.SelectedIndex > 0 && GroupOf(a) != (source.SelectedIndex == 1 ? "" : groups[source.SelectedIndex - 2]))) continue;
                shown.Add(j);
                var cb = new CheckBox { Content = a[0], IsChecked = picked.Contains(j) };
                cb.IsCheckedChanged += (_, _) => { if (cb.IsChecked == true) picked.Add(j); else picked.Remove(j); Counts(); };
                var label = Group(a); if (moves.TryGetValue(j, out var target)) label += "   →   " + (target == "" ? "未分组" : target);
                accounts.Children.Add(GridOf("*,*", cb, Text(label, 13, Purple)));
            }
        }
        searchBox.TextChanged += (_, _) => Refresh(); source.SelectionChanged += (_, _) => Refresh();
        review.IsCheckedChanged += (_, _) => Refresh(); require2.IsCheckedChanged += (_, _) => Refresh();
        var left = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        left.Children.Add(Stack(Text("批量分组", 22, Ink, true), GridOf("*,8,150", searchBox, null, source),
          GridOf("Auto,8,Auto,8,Auto,8,Auto", Btn("全选结果", () => { picked.UnionWith(shown); Refresh(); }), null,
          Btn("清空选择", () => { picked.Clear(); Refresh(); }), null, require2, null, review)));
        var scroll = new ScrollViewer { Content = accounts }; Grid.SetRow(scroll, 1); left.Children.Add(scroll);
        var right = Stack(count, Text("移入分组", 18, Ink, true), dest, fresh, Btn("分配所选", () =>
        {
            if (picked.Count == 0) { Message("请先勾选账号。"); return; }
            var n = fresh.Text?.Trim() ?? "";
            if (n != "")
            {
                if (!GroupValid(n) || names.Contains(n, StringComparer.OrdinalIgnoreCase)) { Message("请检查新分组名。"); return; }
                names.Add(n); dest.ItemsSource = new[] { "未分组" }.Concat(names).ToList(); dest.SelectedIndex = names.Count; fresh.Text = "";
            }
            else n = dest.SelectedIndex <= 0 ? "" : names[dest.SelectedIndex - 1];
            history.Push(new(moves)); foreach (int j in picked) { if (GroupOf(rows[j]) == n) moves.Remove(j); else moves[j] = n; }
            picked.Clear(); Refresh(); Message("已分配，保存后生效。");
        }), Btn("撤销上次", () => { if (history.TryPop(out var prior)) { moves = prior; Refresh(); } }), Btn("保存移动", () =>
        {
            if (picked.Count > 0 || moves.Count == 0) { Message("请先分配所有已选账号。"); return; }
            var data = rows.ToList(); foreach (var item in moves) data[item.Key] = SetGroup(rows[item.Key], item.Value);
            Save(data, names.Where(n => groups.Contains(n) || moves.ContainsValue(n)).ToList()); Home(); Message("已保存分组调整。");
        }, true), Btn("放弃更改并返回", Home));
        Page(GridOf("*,12,280", Card(left), null, Card(right, Soft))); search = searchBox; Refresh();
    }
    public static int SelfTest()
    {
        string seed = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
#if TEST
        var fixture=File.ReadAllBytes("windows-fixture.zvault");
        var demo=Derive("Abcdefgh12",fixture[4..20]);
        var opened=Open(fixture,demo);
        if(opened.Accounts.Count!=9||opened.Accounts[0][2]!=seed||opened.Accounts[0][3]!="其他"||opened.Accounts[0][1]!="demo-1234!@#")return 5;
        var salt2=RandomNumberGenerator.GetBytes(16);
        File.WriteAllBytes("mac-fixture.zvault",Seal(Derive("integration-demo",salt2),salt2,opened.Accounts,opened.Groups,true));
#endif
        if (Otp(seed, 59) != "287082") return 2;
        var s = RandomNumberGenerator.GetBytes(16); var k = Derive("integration-demo", s);
        var b = Seal(k, s, new() { new[] { "demo", "mock-value", seed, "测试" } }, new() { "测试" }, true);
        if (Open(b, k).Accounts.Single()[3] != "测试") return 3;
        b[42] ^= 1; try { Open(b, k); return 4; } catch (CryptographicException) { }
        return 0;
    }
}

