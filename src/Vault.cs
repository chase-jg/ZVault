using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Buffers.Binary;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shell;
using System.Windows.Threading;
using System.Windows.Automation;
using Microsoft.Win32;
using Shape = System.Windows.Shapes.Path;
using HA = System.Windows.HorizontalAlignment;
using VA = System.Windows.VerticalAlignment;
using V = System.Windows.Visibility;

partial class Vault : Window
{



    const string Ink = "#16182C", Sub = "#63667D", Violet = "#6249DC", Pale = "#F0EDFF", Line = "#E4E5EF", White = "#FFFFFF", None = "Transparent", Red = "#BF3351", Green = "#167865";
    static Brush C(string s) { var x = (SolidColorBrush)new BrushConverter().ConvertFromString(s); x.Freeze(); return x; }
    static Brush Grad(string a, string b) { var x = new LinearGradientBrush(((SolidColorBrush)C(a)).Color, ((SolidColorBrush)C(b)).Color, 27); x.Freeze(); return x; }
    static DropShadowEffect Shadow(int blur = 25, int depth = 6, double opacity = .085) => new() { Color = Color.FromRgb(47, 30, 110), BlurRadius = blur, Opacity = opacity, ShadowDepth = depth, Direction = 270 };
    static BitmapImage Img(string s) { var b = new BitmapImage(); b.BeginInit(); b.StreamSource = typeof(Vault).Assembly.GetManifestResourceStream(s); b.CacheOption = BitmapCacheOption.OnLoad; b.EndInit(); b.Freeze(); return b; }
    static readonly BitmapImage logo = Img("logo.png"), cover = Img("cover.png");
    static readonly Dictionary<string, string> paths = new()
    {
        ["lock"] = "M7 11V7a5 5 0 0 1 10 0V11 M6 11H18Q20 11 20 13V19Q20 21 18 21H6Q4 21 4 19V13Q4 11 6 11 M12 15V17",
        ["unlock"] = "M7 11V7a5 5 0 0 1 10 -1 M6 11H18Q20 11 20 13V19Q20 21 18 21H6Q4 21 4 19V13Q4 11 6 11 M12 15V17",
        ["key"] = "M14 3a6 6 0 1 1 -3.4 10.9L4 20.5H2V17L8.7 10.4A6 6 0 0 1 14 3Z M15 7L16 8 M5 15L7 17",
        ["person"] = "M16 7A4 4 0 1 1 8 7A4 4 0 1 1 16 7 M4 21V19Q4 14 12 14Q20 14 20 19V21",
        ["copy"] = "M10 8H19Q21 8 21 10V19Q21 21 19 21H10Q8 21 8 19V10Q8 8 10 8Z M15 5Q15 3 13 3H5Q3 3 3 5V13Q3 15 5 15",
        ["eye"] = "M2 12Q12 -4 22 12Q12 28 2 12Z M15 12a3 3 0 1 1-6 0a3 3 0 1 1 6 0",
        ["off"] = "M3 3L21 21M9 5Q17 3 22 12L19 16 M5 8L2 12Q7 20 15 19 M10 10L14 14",
        ["find"] = "M17.5 10.5a7 7 0 1 1-14 0a7 7 0 1 1 14 0M16 16L21 21",
        ["ok"] = "M4 12L9 17L20 6",
        ["plus"] = "M4 12H20 M12 4V20",
        ["close"] = "M5 5L19 19M19 5L5 19",
        ["min"] = "M5 12H19",
        ["max"] = "M5 5H19V19H5Z",
        ["restore"] = "M4 8H16V20H4Z M8 8V4H20V16H16",
        ["edit"] = "M4 15L16 3Q17 2 18 3L21 6Q22 7 21 8L9 20L3 21Z M14 5L19 10",
        ["delete"] = "M3 6H21M9 6V3H15V6M6 6L7 21H17L18 6M10 10V17M14 10V17",
        ["shield"] = "M12 2Q17 5 20 5V11Q20 18 12 22Q4 18 4 11V5Q7 5 12 2Z M8.5 12L11 14.5L16 9.5",
        ["clock"] = "M21 12A9 9 0 1 1 3 12A9 9 0 1 1 21 12 M12 7V12L15 14",
        ["backup"] = "M4 14V19Q4 21 6 21H18Q20 21 20 19V14M12 3V16M7 11L12 16L17 11",
        ["import"] = "M4 14V19Q4 21 6 21H18Q20 21 20 19V14M12 3V16M7 8L12 3L17 8",
        ["code"] = "M5 3H19Q21 3 21 5V19Q21 21 19 21H5Q3 21 3 19V5Q3 3 5 3 M7 10H7.6M12 10H12.6M16.5 10H17M7 14H7.6M12 14H12.6M16.5 14H17",
        ["right"] = "M5 12H19M13 6L19 12L13 18",
        ["pc"] = "M4 4H20Q22 4 22 6V16H2V6Q2 4 4 4 M8 20H16 M12 16V20",
        ["info"] = "M21 12A9 9 0 1 1 3 12A9 9 0 1 1 21 12M12 11V16M12 7V7.5",
        ["folder"] = "M2 7V5Q2 4 4 4H10L12 7H20Q22 7 22 9V18Q22 20 20 20H4Q2 20 2 18Z M3 10H21"
    };
    static Viewbox I(string id, string color = Sub, double size = 19)
    {
        var canvas = new Canvas { Width = 24, Height = 24 }; canvas.Children.Add(new Shape { Data = Geometry.Parse(paths[id]), Stroke = C(color), StrokeThickness = 1.85, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round });
        return new Viewbox { Width = size, Height = size, Child = canvas, VerticalAlignment = VA.Center };
    }
    static TextBlock Tx(string text, double size = 14, string col = Ink, bool bold = false) => new() { Text = text, FontSize = size, Foreground = C(col), FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VA.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    static TextBlock Wrap(string s, double size = 13, string color = Sub) { var t = Tx(s, size, color); t.TextWrapping = TextWrapping.Wrap; t.LineHeight = size + 8; return t; }
    static StackPanel Stack(bool horizontal, params UIElement[] all) { var o = new StackPanel { Orientation = horizontal ? Orientation.Horizontal : Orientation.Vertical, VerticalAlignment = VA.Center }; foreach (var v in all) if (v != null) o.Children.Add(v); return o; }
    static StackPanel Row(params UIElement[] all) => Stack(true, all);
    static StackPanel Col(params UIElement[] all) => Stack(false, all);
    static T M<T>(T a, double l = 0, double t = 0, double r = 0, double b = 0) where T : FrameworkElement { a.Margin = new Thickness(l, t, r, b); return a; }
    static T Mid<T>(T a) where T : FrameworkElement { a.HorizontalAlignment = HA.Center; a.VerticalAlignment = VA.Center; return a; }
    static Grid G(string columns = "*", string lines = "*")
    {
        var g = new Grid(); GridLength Len(string n) => n == "a" ? GridLength.Auto : n.EndsWith("*") ? new(n == "*" ? 1 : int.Parse(n.TrimEnd('*')), GridUnitType.Star) : new(int.Parse(n));
        foreach (var w in columns.Split(' ')) g.ColumnDefinitions.Add(new() { Width = Len(w) });
        foreach (var h in lines.Split(' ')) g.RowDefinitions.Add(new() { Height = Len(h) }); return g;
    }
    static T Add<T>(Grid grid, T v, int x = 0, int y = 0) where T : UIElement { Grid.SetColumn(v, x); Grid.SetRow(v, y); grid.Children.Add(v); return v; }
    static Border Box(UIElement child, string bg = White, double radius = 12, string outline = null, double pad = 0) => new() { Child = child, Background = C(bg), CornerRadius = new(radius), BorderBrush = outline == null ? null : C(outline), BorderThickness = new(outline == null ? 0 : 1), Padding = new(pad) };
    static readonly ControlTemplate buttonTemplate = (ControlTemplate)XamlReader.Parse("""
 <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="Button">
 <Grid><Border x:Name="body" Background="{TemplateBinding Background}" BorderThickness="{TemplateBinding BorderThickness}" BorderBrush="{TemplateBinding BorderBrush}" CornerRadius="10"/>
 <Border x:Name="hover" CornerRadius="10" IsHitTestVisible="False"/><ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center" Margin="{TemplateBinding Padding}"/></Grid>
 <ControlTemplate.Triggers>
 <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="hover" Property="Background" Value="#145956A2"/></Trigger>
 <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="body" Property="BorderBrush" Value="#9582FB"/><Setter TargetName="body" Property="BorderThickness" Value="2"/></Trigger>
 <Trigger Property="IsPressed" Value="True"><Setter TargetName="hover" Property="Background" Value="#2F474385"/></Trigger>
 <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value=".46"/></Trigger>
 </ControlTemplate.Triggers></ControlTemplate>
 """);
    Button Btn(string label, string icon, Action action, string mode = "", double h = 38, string help = null)
    {
        var color = mode switch { "main" => White, "soft" => Violet, "red" => Red, "plain" => Sub, _ => Ink };
        var b = new Button { Template = buttonTemplate, Cursor = Cursors.Hand, Height = h, Background = mode == "main" ? Grad("#7854F1", "#5940DA") : C(mode switch { "soft" => Pale, "red" => "#FFF1F3", "border" => White, _ => None }), BorderBrush = C(Line), BorderThickness = new(mode == "border" ? 1 : 0), Padding = new Thickness(label == "" ? 0 : 13, 0, label == "" ? 0 : 13, 0) };
        if (label == "") b.Width = h;
        b.Content = Row(icon == null ? null : I(icon, color, h >= 44 ? 20 : 17), label == "" ? null : M(Tx(label, h >= 44 ? 15 : 14, color, mode == "main"), icon == null ? 0 : 7));
        if (help != null) b.ToolTip = help; AutomationProperties.SetName(b, help ?? label);
        b.Click += (_, _) => Run(action); return b;
    }
    void Run(Action action) { try { action(); } catch (CryptographicException) { Error("主密码不正确，或文件已损坏。"); } catch (UnauthorizedAccessException) { Error("无法访问文件，请检查本地文件夹权限。"); } catch (IOException) { Error("无法读写密码库。请确认文件可用，并重新打开。"); } catch (Exception) { Error("未能完成操作，请检查文件或输入内容。"); } }
    static FrameworkElement Brand() => Row(new Image { Source = logo, Width = 34, Height = 34 }, M(new TextBlock { Text = "ZVault", FontSize = 23, FontWeight = FontWeights.Bold, Foreground = C(Ink), VerticalAlignment = VA.Center }, 10));
    Grid root = new(), screen = new(), overlay = new(); Border toast; TextBlock err; Action cancelDialog; Button submit;
    long toastUntil, hideAt; bool shown; ListBox list; TextBox query; TextBlock counter, seconds, number, password; Button reveal; Shape arc; Grid page; string lastOtp = ""; string import;
    DispatcherTimer ticker = new() { Interval = TimeSpan.FromMilliseconds(250) };
    void Notify(string s, bool error = false)
    {
        toast.Child = Row(I(error ? "info" : "ok", error ? "#FFB1B1" : "#91EBCD", 17), M(Tx(s, 13, White), 9)); toast.Visibility = V.Visible; toastUntil = Environment.TickCount64 + 3100;
    }
    void Error(string s) { if (err != null) { err.Text = s; err.Visibility = V.Visible; } else Notify(s, true); }
    void ResetUI()
    {
        counter = listMsg = null; filterButton = null; ForgetDetail(); Keyboard.ClearFocus(); FocusManager.SetFocusedElement(this, null); overlay.Children.Clear(); overlay.Visibility = V.Collapsed; screen.IsEnabled = true; screen.Children.Clear(); toast.Visibility = V.Collapsed; err = null; list = null; query = null; submit = null; cancelDialog = null; page = null; arc = null; number = null; seconds = null; password = null; reveal = null; shown = false;
    }
    class Field
    {
        public PasswordBox Secret; public TextBox Plain; public Border Frame; public Action Changed;
        public string Value { get => Secret != null ? Secret.Password : Plain.Text; set { if (Secret != null) Secret.Password = value; else Plain.Text = value; } }
        public void Focus() { if (Secret != null) Secret.Focus(); else Plain.Focus(); }
        public Field(Vault host, string title, string icon, bool protect = true, bool peek = true)
        {
            var g = G("a * a"); Add(g, M(I(icon, "#87859C", 18), 14, 0, 10)); Frame = Box(g, "#FBFBFE", 11, "#DCDDEA"); Frame.Height = 47;
            Plain = new TextBox { Background = Brushes.Transparent, BorderThickness = new(0), VerticalContentAlignment = VA.Center, FontSize = 15, Foreground = C(Ink), CaretBrush = C(Violet), MaxLength = 65535, IsUndoEnabled = false };
            AutomationProperties.SetName(Plain, title); Add(g, Plain, 1);
            if (protect)
            {
                Plain.Visibility = V.Collapsed; Secret = new PasswordBox { BorderThickness = new(0), VerticalContentAlignment = VA.Center, FontSize = 16, Background = Brushes.Transparent, PasswordChar = '●', MaxLength = 65535, Foreground = C(Ink) };
                AutomationProperties.SetName(Secret, title); Add(g, Secret, 1); Secret.PasswordChanged += (_, _) => Changed?.Invoke();
                if (peek)
                {
                    var eye = host.Btn("", "eye", () => { }, "plain", 34, "按住查看"); Add(g, M(eye, 0, 0, 6), 2);
                    void Peek() { Plain.Text = Secret.Password; Plain.IsReadOnly = true; Plain.IsHitTestVisible = false; Secret.Opacity = 0; Plain.Visibility = V.Visible; }
                    void Mask() { Plain.Text = ""; Plain.Visibility = V.Collapsed; Secret.Opacity = 1; }
                    eye.PreviewMouseLeftButtonDown += (_, _) => Peek(); eye.PreviewMouseLeftButtonUp += (_, _) => Mask(); eye.LostMouseCapture += (_, _) => Mask(); eye.MouseLeave += (_, _) => Mask(); eye.LostKeyboardFocus += (_, _) => Mask();
                    eye.PreviewKeyDown += (_, e) => { if (e.Key == Key.Space) Peek(); }; eye.PreviewKeyUp += (_, _) => Mask();
                }
            }
            else Plain.TextChanged += (_, _) => Changed?.Invoke();
            Frame.IsKeyboardFocusWithinChanged += (_, _) => { Frame.BorderBrush = C(Frame.IsKeyboardFocusWithin ? Violet : "#DCDDEA"); Frame.Background = C(Frame.IsKeyboardFocusWithin ? White : "#FBFBFE"); };
        }
    }
    void Gate()
    {
        ResetUI(); scope = null; Wipe(); import = null; DrawGate();
    }
    void DrawGate()
    {
        screen.Children.Clear(); bool exists = File.Exists(path), newFile = !exists && import == null;
        var grid = Add(screen, G("42* 58*"));
        var art = Add(grid, new Grid { Background = new ImageBrush(cover) { Stretch = Stretch.UniformToFill } });
        var brand = Add(art, M(Brand(), 32, 32)); brand.VerticalAlignment = VA.Top;
        var badge = Add(art, M(Box(M(Row(I("pc", "#453C77", 17), M(Tx("数据仅保存在本机", 13, "#453C77"), 8)), 16, 9, 16, 9), "#BFFFFFFF", 24), 0, 0, 0, 36));
        badge.VerticalAlignment = VA.Bottom; badge.HorizontalAlignment = HA.Center;
        var panel = Add(grid, M(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalContentAlignment = VA.Center }, 0, 42, 0, 14), 1);
        var stack = M(Col(), 36, 10, 36, 10); stack.MaxWidth = 376; panel.Content = stack;
        var children = stack.Children;
        children.Add(Tx(newFile ? "创建本地密码库" : exists ? "解锁密码库" : "导入密码库", 29, Ink, true));
        children.Add(M(Wrap(newFile ? "设置主密码，用它解锁这台电脑上的所有账号。" : exists ? "输入主密码，查看你的账号和动态验证码。" : "输入原主密码。导入会创建副本，原文件保持不变。", 14), 0, 9, 0, 27));
        var master = new Field(this, "主密码", "lock"); var confirm = new Field(this, "确认主密码", "lock");
        children.Add(M(Tx("主密码", 14, Ink, true), 0, 0, 0, 9)); children.Add(master.Frame);
        if (newFile)
        {
            var a = Tx("至少 10 位", 12.5, Sub); var b = Tx("大写、小写、数字、符号中至少三类", 12.5, Sub);
            var ac = Box(null, "#B3B5C7", 6); ac.Width = ac.Height = 6; var bc = Box(null, "#B3B5C7", 6); bc.Width = bc.Height = 6;
            children.Add(M(Row(ac, M(a, 6, 0, 16), bc, M(b, 6)), 1, 9, 0, 19));
            master.Changed = () => { var s = master.Value; bool length = s.EnumerateRunes().Count() >= 10, types = Valid(s + "          "); ac.Background = a.Foreground = C(length ? Green : Sub); bc.Background = b.Foreground = C(types ? Green : Sub); };
            children.Add(M(Tx("确认主密码", 14, Ink, true), 0, 0, 0, 9)); children.Add(confirm.Frame);
        }
        err = M(Wrap("", 13, Red), 0, 8); err.Visibility = V.Collapsed; children.Add(err);
        submit = Btn(newFile ? "创建密码库" : exists ? "解锁" : "导入并解锁", newFile ? "plus" : "unlock", () =>
        {
            if (newFile && !Valid(master.Value)) { Error("请按上方要求设置主密码。"); return; }
            if (newFile && master.Value != confirm.Value) { Error("两次输入的主密码不一致。"); return; }
            if (master.Value.Length == 0) { Error("请输入主密码。"); return; }
            Unlock(master.Value, exists, import); master.Value = confirm.Value = "";
        }, "main", 47); submit.IsDefault = true; children.Add(M(submit, 0, 24));
        if (!exists) children.Add(M(Btn(newFile ? "导入已有密码库" : "返回新建密码库", newFile ? "import" : null, () =>
        {
            if (newFile) { var dialog = new OpenFileDialog { Filter = "ZVault 密码库|*.zvault" }; if (dialog.ShowDialog(this) != true) return; import = dialog.FileName; } else import = null;
            DrawGate();
        }, "border", 43), 0, 12));
        children.Add(M(Mid(Row(I("info", "#888A9D", 15), M(Tx("主密码无法找回，请妥善保管", 12.5, Sub), 7))), 0, 24));
        Dispatcher.BeginInvoke(new Action(master.Focus), DispatcherPriority.Input);
    }
    void Unlock(string p, bool exists, string source)
    {
        var b = exists || source != null ? File.ReadAllBytes(source ?? path) : null;
        if (b != null && !Known(b)) { Error("请选择有效的 .zvault 密码库。"); return; }
        var s = b == null ? RandomNumberGenerator.GetBytes(16) : b[4..20]; var k = Derive(p, s);
        try { var a = b == null ? new Contents(new(), new()) : Open(b, k); key = k; salt = s; if (exists) { raw = b; rows = a.Accounts; groups = a.Groups; } else Save(a.Accounts, a.Groups); }
        catch { CryptographicOperations.ZeroMemory(k); key = null; throw; }
        last = Environment.TickCount64; import = null; Home();
    }

    static ControlTemplate ItemTemplate = (ControlTemplate)XamlReader.Parse("""
 <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="ListBoxItem">
 <Border Name="outline" Margin="0,2,1,2" SnapsToDevicePixels="True" Padding="11,10" Background="Transparent" BorderBrush="Transparent" BorderThickness="1" CornerRadius="12">
 <ContentPresenter HorizontalAlignment="Stretch" VerticalAlignment="Center"/></Border>
 <ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="outline" Property="Background" Value="#F1F2F9"/></Trigger>
 <Trigger Property="IsSelected" Value="True"><Setter TargetName="outline" Property="Background" Value="#ECE9FF"/><Setter TargetName="outline" Property="BorderBrush" Value="#DDD6FF"/></Trigger>
 <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="outline" Property="BorderBrush" Value="#9788FB"/></Trigger>
 </ControlTemplate.Triggers></ControlTemplate>
 """);
    static Border Avatar(string a, int d)
    {
        int hash = 0; foreach (var c in a) hash = (hash * 31 + c) % 997;
        var (bg, fg) = new[] { ("#E3DDFF", "#6645D2"), ("#CDEFF1", "#007F80"), ("#FFE1D0", "#BC5723"), ("#DAE9FF", "#3067CA"), ("#FFDFEB", "#B84675"), ("#D9F4E7", "#178061") }[hash % 6];
        var initial = a.Trim().Length == 0 ? "?" : System.Globalization.StringInfo.GetNextTextElement(a.Trim()).ToUpperInvariant();
        var o = Box(Mid(Tx(initial, d * .46, fg, true)), bg, d * .31); o.Width = o.Height = d; return o;
    }
    static Border Divider() => new() { Background = C(Line), Height = 1 };
    bool twoOnly;
    TextBox fullPassword; StackPanel details; Border codeCard; Grid detailGrid; FrameworkElement detailTitle;
    static Style ThinScroll() => (Style)XamlReader.Parse("""
 <Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="ScrollBar">
 <Setter Property="Width" Value="9"/><Setter Property="Template"><Setter.Value>
 <ControlTemplate TargetType="ScrollBar"><Grid Background="Transparent">
 <Track Name="PART_Track" IsDirectionReversed="True" Orientation="Vertical">
 <Track.DecreaseRepeatButton><RepeatButton Command="ScrollBar.PageUpCommand" Opacity="0"/></Track.DecreaseRepeatButton>
 <Track.IncreaseRepeatButton><RepeatButton Command="ScrollBar.PageDownCommand" Opacity="0"/></Track.IncreaseRepeatButton>
 <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType="Thumb">
 <Border Name="Rail" Background="#D0CFDF" CornerRadius="3" Width="5" Margin="1,2,1,2"/>
 <ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Rail" Property="Background" Value="#A6A0D4"/></Trigger></ControlTemplate.Triggers>
 </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
 </Track></Grid></ControlTemplate></Setter.Value></Setter></Style>
 """);
    void Compact()
    {
        if (details == null) return;
        bool small = page.ActualHeight < 555;
        details.Margin = small ? new Thickness(24, 7, 24, 7) : new Thickness(36, 30, 36, 30);
        codeCard.Height = small ? 127 : 156; detailGrid.Margin = small ? new Thickness(20, 14, 20, 14) : new Thickness(24, 22, 22, 21);
        detailTitle.Margin = new Thickness(0, 0, 0, small ? 14 : 26);
    }
    void ForgetDetail() { details = null; detailTitle = null; detailGrid = null; codeCard = null; fullPassword = null; }
    TextBlock listMsg; Button filterButton;
    void Home()
    {
        ResetUI(); twoOnly = false; var g = Add(screen, G("320 *", "69 *"));
        var top = Add(g, Box(null, White, 0, Line)); Grid.SetColumnSpan(top, 2); top.BorderThickness = new(0, 0, 0, 1);
        var bar = G("a * a"); top.Child = bar;
        Add(bar, M(Brand(), 25));
        var badges = Add(bar, Row(I("shield", Green, 17), M(Tx("本地加密", 13, Green), 6), M(new Border { Width = 1, Height = 15, Background = C(Line) }, 18, 0, 18), I("clock", Sub, 16), M(Tx("闲置 5 分钟自动锁定", 13, Sub), 6)), 1); badges.HorizontalAlignment = HA.Center;
        var lockbtn = Add(bar, M(Btn("锁定", "lock", Gate, "soft", 34, "锁定  Ctrl + L"), 0, 0, 138), 2); WindowChrome.SetIsHitTestVisibleInChrome(lockbtn, true);
        var side = Add(g, Box(null, "#FAFAFE", 0, Line), 0, 1); side.BorderThickness = new(0, 0, 1, 0); var nav = G("*", "a a a * a"); side.Child = nav;
        var title = Add(nav, M(G("* a a"), 20, 21, 19, 16));
        counter = Tx("", 13, Violet, true); Add(title, Row(Tx("账号", 21, Ink, true), M(Box(M(counter, 8, 2, 8, 2), Pale, 10), 9)));
        Add(title, M(Btn("批量分组", null, Batch, "soft", 35, "批量分组"), 0, 0, 7), 1);
        Add(title, Btn("添加", "plus", () => Editor(false, true), "main", 35, "添加账号  Ctrl + N"), 2);
        var search = Add(nav, M(Box(null, White, 11, Line), 19, 0, 19), 0, 1); search.Height = 41;
        var sg = G("a * a"); search.Child = sg; Add(sg, M(I("find", Sub), 12, 0, 8)); var ph = Add(sg, Tx("搜索账号", 13.5, "#838398"), 1);
        query = Add(sg, new TextBox { FontSize = 14, Foreground = C(Ink), BorderThickness = new(0), Background = Brushes.Transparent, VerticalContentAlignment = VA.Center, IsUndoEnabled = false }, 1);
        AutomationProperties.SetName(query, "搜索账号");
        var keyHint = Add(sg, M(Tx("Ctrl K", 11.5, "#9496A6"), 0, 0, 12), 2);
        var clear = Add(sg, M(Btn("", "close", () => query.Clear(), "plain", 28, "清除搜索"), 0, 0, 6), 2);
        clear.Visibility = V.Collapsed;
        query.IsKeyboardFocusedChanged += (_, _) => search.BorderBrush = C(query.IsKeyboardFocused ? Violet : Line);
        query.TextChanged += (_, _) => { bool empty = query.Text == ""; ph.Visibility = keyHint.Visibility = empty ? V.Visible : V.Collapsed; clear.Visibility = empty ? V.Collapsed : V.Visible; Filter(selected); };
        var choices = Add(nav, M(Col(), 19, 10, 19, 4), 0, 2);
        var folders = G("* a"); choices.Children.Add(folders);
        scope = Add(folders, Btn("", null, () => GroupList(false), "border", 38, "切换或管理分组")); scope.Width = double.NaN;
        Add(folders, M(Btn("新建分组", "plus", () => GroupName(null, false), "soft", 38, "新建分组"), 8), 1);
        var options = M(G("* a"), 2, 6); choices.Children.Add(options);
        listMsg = Add(options, Tx("全部账号", 12.5, Sub));
        filterButton = Add(options, Btn("仅看 2FA", "code", () => { twoOnly = !twoOnly; filterButton.Background = C(twoOnly ? Pale : None); Filter(selected); }, "plain", 31), 1);
        var wrap = Add(nav, M(G(), 12, 0, 10), 0, 3);
        // The row template supplies the keyboard cue. Avoid WPF's full-list dotted adorner.
        list = Add(wrap, new ListBox { FocusVisualStyle = null, Background = Brushes.Transparent, BorderThickness = new(0), HorizontalContentAlignment = HA.Stretch, Padding = new(0) });
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled); ScrollViewer.SetVerticalScrollBarVisibility(list, ScrollBarVisibility.Auto);
        list.SelectionChanged += (_, _) => { if (list.SelectedItem is ListBoxItem b) ShowRow((string[])b.Tag); };
        var foot = Add(nav, M(Col(Divider(), M(Mid(Row(Btn("加密备份", "backup", Backup, "plain"), M(Btn("修改主密码", "key", () => Editor(true), "plain"), 3))), 0, 12, 0, 12)), 13), 0, 4);
        page = Add(g, G(), 1, 1); page.SizeChanged += (_, _) => Compact(); page.Background = Grad("#F6F7FC", "#F5F4FC");
        Filter();
    }
    void Backup()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Backups"); Directory.CreateDirectory(folder);
        var name = Path.Combine(folder, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".zvault"); File.Copy(path, name);
        Notify("加密备份已保存到程序目录下的 Backups 文件夹");
    }
    void Filter(string[] target = null)
    {
        UpdateScope();
        list.Items.Clear(); ListBoxItem current = null;
        foreach (var a in rows)
        {
            if (filterGroup != null && GroupOf(a) != filterGroup) continue;
            if ((twoOnly && a[2] == "") || !a[0].Contains(query.Text.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
            var line = G("a * a"); Add(line, Avatar(a[0], 36));
            var accountName = Tx(a[0], 14, Ink, true);
            Add(line, M(Col(accountName, filterGroup == null && GroupOf(a) != "" ? M(Tx(GroupOf(a), 12, Sub), 0, 2) : null), 11, 0, 6), 1);
            if (a[2] != "") Add(line, Box(M(Tx("2FA", 11, Violet, true), 6, 2, 6, 2), "#F4F1FF", 6), 2).VerticalAlignment = VA.Center;
            var b = new ListBoxItem { FocusVisualStyle = null, HorizontalContentAlignment = HA.Stretch, Template = ItemTemplate, Content = line, Tag = a, ToolTip = a[0] };
            AutomationProperties.SetName(b, a[0]); list.Items.Add(b); if (a == target) current = b;
        }
        counter.Text = rows.Count.ToString();
        listMsg.Text = twoOnly || query.Text != "" ? $"匹配 {list.Items.Count} 项" : $"账号列表  ·  {list.Items.Count}";
        if (list.Items.Count == 0) { ShowRow(null); return; }
        list.SelectedItem = current ?? list.Items[0]; list.ScrollIntoView(list.SelectedItem);
    }
    static FrameworkElement IconTile(string id, string color = Sub, string bg = "#F3F4FA", int size = 40)
    {
        var b = Box(I(id, color, size * .53), bg, size * .3); b.Width = b.Height = size; return b;
    }
    void ShowRow(string[] a)
    {
        ForgetDetail(); selected = a; page.Children.Clear(); lastOtp = ""; shown = false; password = null; reveal = null; arc = null;
        if (a == null)
        {
            bool empty = rows.Count == 0 || filterGroup != null && !rows.Any(r => GroupOf(r) == filterGroup);
            var card = Mid(Col(Mid(IconTile(empty ? "person" : "find", Violet, Pale, 72)), M(Mid(Tx(empty ? (rows.Count == 0 ? "添加第一个账号" : "这个分组还没有账号") : "没有匹配的账号", 23, Ink, true)), 0, 22, 0, 8), Mid(Tx(empty ? (rows.Count == 0 ? "保存账号、密码和可选的 2FA 密钥。" : "可直接添加，或从「全部账号」中选择账号移入。") : "试试其他关键词，或清除当前筛选。", 14, Sub)),
            M(Mid(empty ? Btn("添加账号", "plus", () => Editor(false, true), "main", 44) : Btn("清除筛选", null, () => { SetScope(null); }, "soft", 42)), 0, 24))); Add(page, card); return;
        }
        var sc = Add(page, new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalContentAlignment = VA.Center });
        var content = details = M(Col(), 36, 30, 36, 30); content.MaxWidth = 740; sc.Content = content;
        var head = G("a * a"); detailTitle = head; Add(head, Avatar(a[0], 62));
        var name = Tx(a[0].IndexOf('@') > 0 ? a[0].Split('@')[0] : a[0], 23, Ink, true); name.ToolTip = a[0];
        Add(head, M(Col(name, M(Row(I(a[2] == "" ? "person" : "shield", a[2] == "" ? Sub : Green, 16), M(Tx(a[2] == "" ? "未设置动态验证码" : "已保存 2FA 密钥", 13, a[2] == "" ? Sub : Green), 5)), 0, 6)), 16, 0, 14), 1);
        var move = Btn("", "folder", () => GroupList(true), "soft", 38, "移动到分组"); move.Width = double.NaN; move.MaxWidth = 128; move.Padding = new Thickness(9, 0, 9, 0);
        var moveRow = G("a *"); Add(moveRow, I("folder", Violet, 17)); Add(moveRow, M(Tx(GroupLabel(GroupOf(a)), 13, Violet), 6), 1); move.Content = moveRow;
        move.ToolTip = "移动到分组 · " + GroupLabel(GroupOf(a));
        Add(head, Row(M(move, 0, 0, 8), Btn("编辑", "edit", () => Editor(false), "border")), 2);
        content.Children.Add(M(head, 0, 0, 0, 26));
        var account = G("a * a"); Add(account, IconTile("person")); var label = Tx(a[0], 17, Ink, true); label.ToolTip = a[0]; Add(account, M(Col(Tx("账号", 13, Sub), M(label, 0, 5)), 16, 0, 10), 1);
        Add(account, Btn("复制", "copy", () => Copy(selected[0]), "soft", 37, "复制账号"), 2);
        var passRow = G("a * a a"); Add(passRow, IconTile("key"));
        password = Tx("••••••••••••", 19, Ink, true);
        var pv = G(); Add(pv, password);
        fullPassword = Add(pv, new TextBox { FontSize = 16, Foreground = C(Ink), Height = 25, BorderThickness = new(0), Background = Brushes.Transparent, IsReadOnly = true, IsUndoEnabled = false, VerticalContentAlignment = VA.Center, Visibility = V.Collapsed, ContextMenu = null });
        AutomationProperties.SetName(fullPassword, "显示的密码");
        Add(passRow, M(Col(Tx("密码", 13, Sub), M(pv, 0, 5)), 16, 0, 7), 1);
        reveal = Add(passRow, M(Btn("", "eye", () => Reveal(!shown), "plain", 35, "显示密码"), 0, 0, 10), 2);
        Add(passRow, Btn("复制", "copy", () => Copy(selected[1]), "soft", 37, "复制密码"), 3);
        var credentials = Box(Col(M(account, 0, 19, 0, 19), Divider(), M(passRow, 0, 19, 0, 19)), White, 18, Line);
        credentials.Padding = new(22, 0, 22, 0); var nest = G(); Add(nest, Box(null, White, 18)).Effect = Shadow(18, 4, .045); Add(nest, credentials); content.Children.Add(nest);
        bool enabled = a[2] != ""; var two = detailGrid = G("* a", "a a");
        var hero = codeCard = Box(null, White, 18, enabled ? "#DAD5FF" : Line); hero.Height = 156;
        var bg = new Grid { ClipToBounds = true }; hero.Child = bg;
        if (enabled)
        {
            hero.Background = Grad("#F2EFFF", "#E6E5FF");
            var curves = new Canvas { Width = 310, Height = 150, Opacity = .38, HorizontalAlignment = HA.Right, Margin = new Thickness(0, 0, 11, 0), VerticalAlignment = VA.Bottom, IsHitTestVisible = false };
            for (int j = 0; j < 17; j++) curves.Children.Add(new Shape { Stroke = C("#C4B9FA"), StrokeThickness = .9, Data = Geometry.Parse(FormattableString.Invariant($"M{j * 5 + 2},149 C{170 + j * 3},140 {136 + j * 7},{20 + j * 5} 309,{24 + j * 5}")) });
            bg.Children.Add(curves);
        }
        bg.Children.Add(M(two, 24, 22, 22, 21));
        Add(two, Row(I("code", Violet, 20), M(Tx("动态验证码", 15, "#423580", true), 8), M(Tx("2FA", 12, Violet, true), 9)));
        if (enabled)
        {
            number = Add(two, new TextBlock { FontFamily = new FontFamily("Consolas"), FontWeight = FontWeights.Bold, FontSize = 43, VerticalAlignment = VA.Center, Foreground = C("#372578") }, 0, 1);
            var circle = G(); circle.Width = circle.Height = 34; Add(circle, new System.Windows.Shapes.Ellipse { Stroke = C("#D7D1FF"), StrokeThickness = 3 });
            arc = Add(circle, new Shape { Stroke = C(Violet), StrokeThickness = 3, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
            seconds = Add(circle, Mid(Tx("", 12.5, Violet, true)));
            var right = Add(two, Row(M(circle, 0, 0, 8), Tx("秒后刷新", 13, "#514195")), 1); right.HorizontalAlignment = HA.Right;
            var copy = Add(two, Btn("复制验证码", "copy", () => Copy(Otp(selected[2], Now)), "main", 42), 1, 1); copy.VerticalAlignment = VA.Bottom; copy.HorizontalAlignment = HA.Right;
            RefreshCode();
        }
        else { Add(two, M(Tx("添加 2FA 密钥后，在这里查看验证码。", 13, Sub), 0, 19, 6), 0, 1); Add(two, M(Btn("添加密钥", "plus", () => Editor(false), "soft"), 0, 19), 1, 1); }
        content.Children.Add(M(hero, 0, 18));
        content.Children.Add(M(Mid(Row(I("lock", "#84879A", 15), M(Tx("复制后 30 秒自动清理剪贴板", 12.5, "#797D92"), 6))), 0, 17)); Compact();
    }
    void Reveal(bool yes)
    {
        if (reveal == null || selected == null) return;
        shown = yes; hideAt = Environment.TickCount64 + 12000;
        password.Visibility = yes ? V.Collapsed : V.Visible; fullPassword.Text = yes ? selected[1] : ""; fullPassword.Visibility = yes ? V.Visible : V.Collapsed;
        reveal.Content = I(yes ? "off" : "eye", Sub, 18); reveal.ToolTip = yes ? "隐藏密码" : "显示密码"; AutomationProperties.SetName(reveal, reveal.ToolTip.ToString());
    }
    void RefreshCode()
    {
        if (arc == null || selected == null) return;
        long t = Now; int n = 30 - (int)(t % 30);
        if (lastOtp == t.ToString()) return; lastOtp = t.ToString();
        string s = Otp(selected[2], t); number.Text = s[..3] + " " + s[3..];
        seconds.Text = n.ToString(); double ang = Math.Min(n / 30d, .9999) * 2 * Math.PI;
        var p = new PathFigure { StartPoint = new Point(17, 1.5) }; p.Segments.Add(new ArcSegment(new Point(17 + 15.5 * Math.Sin(ang), 17 - 15.5 * Math.Cos(ang)), new Size(15.5, 15.5), 0, n > 15, SweepDirection.Clockwise, true)); arc.Data = new PathGeometry(new[] { p });
        var color = C(n <= 5 ? "#C0521D" : Violet); seconds.Foreground = arc.Stroke = color;
    }

    void Dismiss()
    {
        overlay.Children.Clear(); overlay.Visibility = V.Collapsed; screen.IsEnabled = true; cancelDialog = null; err = null;
        var current = list;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (current == null || current != list || cancelDialog != null || query.IsKeyboardFocused) return;
            if (current.SelectedItem is ListBoxItem row) row.Focus(); else query.Focus();
        }), DispatcherPriority.Input);
    }
    StackPanel Modal(string title, string icon, Action dismiss)
    {
        overlay.Children.Clear(); screen.IsEnabled = false; toast.Visibility = V.Collapsed; overlay.Visibility = V.Visible; cancelDialog = dismiss;
        var content = Col(); var frame = Box(content, White, 23, null, 28); frame.Width = 466; frame.VerticalAlignment = VA.Center;
        var scroll = Add(overlay, new ScrollViewer { Content = frame, VerticalContentAlignment = VA.Center, HorizontalContentAlignment = HA.Center, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new(0, 18, 0, 18) });
        var head = G("a * a"); Add(head, IconTile(icon, Violet, Pale, 40)); Add(head, M(Tx(title, 21, Ink, true), 12), 1); Add(head, Btn("", "close", dismiss, "plain", 32, "关闭  Esc"), 2);
        content.Children.Add(M(head, 0, 0, 0, 22)); err = M(Wrap("", 13, Red), 0, 10); err.Visibility = V.Collapsed;
        return content;
    }
    void Editor(bool change, bool add = false)
    {
        Reveal(false);
        var panel = Modal(change ? "修改主密码" : add ? "添加账号" : "编辑账号", change ? "lock" : add ? "plus" : "edit", Dismiss);
        var box = panel.Children;
        Field Input(string label, string icon, bool mask = true, bool peek = true)
        {
            var f = new Field(this, label, icon, mask, peek); box.Add(M(Tx(label, 13.5, Ink, true), 0, 0, 0, 7)); box.Add(f.Frame); return f;
        }
        var u = Input(change ? "当前主密码" : "账号", change ? "lock" : "person", change); box.Add(new Border { Height = 16 });
        ComboBox picker = null; TextBox groupInput = null;
        if (!change) GroupField(box, add ? filterGroup ?? "" : GroupOf(selected), out picker, out groupInput);
        var p = Input(change ? "新主密码" : "密码", "key"); box.Add(new Border { Height = 16 });
        var s = Input(change ? "确认新主密码" : "2FA 密钥（可选）", change ? "lock" : "code", true, change);
        bool keep = !change && !add && selected[2] != ""; var remove = new CheckBox { Content = "移除已有密钥", Visibility = keep ? V.Visible : V.Collapsed, FontSize = 13, Foreground = C(Red), VerticalContentAlignment = VA.Center };
        if (!change && !add) { u.Value = selected[0]; p.Value = selected[1]; }
        box.Add(M(Wrap(change ? "至少 10 位，大写、小写、数字、符号任选三类。\n旧备份仍使用原主密码。" : keep ? "留空保留原密钥，输入新的 Base32 密钥可替换。" : "支持 Base32 密钥 · SHA-1 · 6 位 · 30 秒刷新", 12.5), 0, 8));
        remove.Checked += (_, _) => { s.Value = ""; s.Frame.IsEnabled = false; }; remove.Unchecked += (_, _) => s.Frame.IsEnabled = true;
        box.Add(M(remove, 0, 10)); box.Add(err); var controls = G("* a a"); box.Add(M(controls, 0, 23));
        if (!change && !add)
        {
            var del = Add(controls, Btn("删除", "delete", () => Delete(), "red", 40)); del.HorizontalAlignment = HA.Left;
        }
        Add(controls, M(Btn("取消", null, Dismiss, "border", 40), 0, 0, 10), 1);
        var confirm = Add(controls, Btn("保存", "ok", () =>
        {
            if (change)
            {
                if (!Valid(p.Value) || s.Value != p.Value) { Error("请检查新主密码是否符合要求，两次输入需一致。"); return; }
                var check = Derive(u.Value, salt); var ok = CryptographicOperations.FixedTimeEquals(key, check); CryptographicOperations.ZeroMemory(check); if (!ok) { Error("当前主密码不正确。"); return; }
                var old = key; var os = salt; var ns = RandomNumberGenerator.GetBytes(16); key = Derive(p.Value, ns); salt = ns;
                try { Save(rows); } catch { CryptographicOperations.ZeroMemory(key); key = old; salt = os; throw; }
                CryptographicOperations.ZeroMemory(old); Dismiss(); Notify("主密码已更新，请重新备份。");
            }
            else
            {
                var secret = s.Value.Trim(); if (secret == "" && keep && remove.IsChecked != true) secret = selected[2];
                if (u.Value.Trim() == "" || p.Value == "") { Error("请输入账号和密码。"); return; }
                if (secret != "") try { Otp(secret, Now); } catch { Error("请检查 2FA 密钥是否为有效的 Base32。"); return; }
                var names = groups.ToList(); string dest = picker.SelectedIndex <= 0 ? "" : groups[picker.SelectedIndex - 1];
                if (groupInput.Visibility == V.Visible) { dest = groupInput.Text.Trim(); if (!CheckGroup(dest, null)) return; names.Add(dest); }
                var a = InGroup(new[] { u.Value.Trim(), p.Value, secret }, dest); var data = rows.ToList(); if (add) data.Add(a); else data[data.IndexOf(selected)] = a;
                Save(data, names); Dismiss(); SetScope(filterGroup == null ? null : dest, a); Notify("账号已保存到本地");
            }
        }, "main", 40), 2); confirm.IsDefault = true;
        Dispatcher.BeginInvoke(new Action(u.Focus), DispatcherPriority.Input);
    }
    void Delete()
    {
        var panel = Modal("删除账号", "delete", Dismiss);
        panel.Children.Add(Wrap("确定删除选中的账号、密码和 2FA 密钥？删除后无法撤销。", 14, Ink));
        panel.Children.Add(M(Tx(selected[0], 16, Ink, true), 0, 15, 0, 12)); panel.Children.Add(err);
        var no = Btn("取消", null, Dismiss, "border", 40);
        var buttons = Row(no, M(Btn("确认删除", "delete", () =>
        {
            Save(rows.Where(r => r != selected).ToList()); Dismiss(); Filter(); Notify("账号已删除");
        }, "red", 40), 10)); buttons.HorizontalAlignment = HA.Right; panel.Children.Add(M(buttons, 0, 12)); no.Focus();
    }
    void Pulse()
    {
        Expire(false); long t = Environment.TickCount64;
        if (t > toastUntil) toast.Visibility = V.Collapsed;
        if (key == null) return;
        if (t - last >= 300000) { Gate(); return; }
        if (shown && t >= hideAt) Reveal(false); RefreshCode();
    }
    void Hotkey(object sender, KeyEventArgs e)
    {
        last = Environment.TickCount64;
        if (key == null) return;
        bool ctrl = Keyboard.Modifiers == ModifierKeys.Control;
        if (ctrl && e.Key == Key.L) { Gate(); e.Handled = true; return; }
        if (cancelDialog != null) { if (e.Key == Key.Escape) { cancelDialog(); e.Handled = true; } return; }
        if (ctrl && e.Key == Key.B) { Batch(); e.Handled = true; return; }
        if (query.IsKeyboardFocused && e.Key == Key.Down && list.Items.Count > 0) { ((ListBoxItem)list.SelectedItem)?.Focus(); e.Handled = true; return; }
        if (ctrl && e.Key == Key.K) { query.Focus(); query.SelectAll(); e.Handled = true; }
        if (ctrl && e.Key == Key.G) { GroupList(false); e.Handled = true; }
        if (ctrl && e.Key == Key.N) { Editor(false, true); e.Handled = true; }
        if (e.Key == Key.Escape) { Reveal(false); if (query.IsKeyboardFocused) query.Clear(); }
        if (e.Key == Key.Enter && list.IsKeyboardFocusWithin && selected != null) { Editor(false); e.Handled = true; }
    }
    public Vault()
    {
        Title = "ZVault · 本地密码库"; Icon = logo; FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI"); FontSize = 14; UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display); TextOptions.SetTextRenderingMode(this, TextRenderingMode.Auto);
        Width = Math.Min(1040, SystemParameters.WorkArea.Width); Height = Math.Min(690, SystemParameters.WorkArea.Height); MinWidth = 870; MinHeight = 525; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        root.Background = C(White); Resources[typeof(ScrollBar)] = ThinScroll(); Background = C(White); WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 42, CornerRadius = new(0), GlassFrameThickness = new(0), UseAeroCaptionButtons = false, ResizeBorderThickness = new(6) });
        Content = root; Add(root, screen); var buttons = Add(root, M(Row(), 0, 10, 9)); buttons.HorizontalAlignment = HA.Right; buttons.VerticalAlignment = VA.Top;
        WindowChrome.SetIsHitTestVisibleInChrome(buttons, true);
        buttons.Children.Add(Btn("", "min", () => SystemCommands.MinimizeWindow(this), "plain", 31, "最小化"));
        var max = Btn("", "max", () => { if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this); else SystemCommands.MaximizeWindow(this); }, "plain", 31, "最大化");
        StateChanged += (_, _) => { max.Content = I(WindowState == WindowState.Maximized ? "restore" : "max", Sub, 17); max.ToolTip = WindowState == WindowState.Maximized ? "还原" : "最大化"; };
        buttons.Children.Add(M(max, 5, 0, 5)); buttons.Children.Add(Btn("", "close", Close, "plain", 31, "关闭"));
        overlay = Add(root, new Grid { Background = C("#610F1232"), Visibility = V.Collapsed });
        WindowChrome.SetIsHitTestVisibleInChrome(overlay, true); KeyboardNavigation.SetTabNavigation(overlay, KeyboardNavigationMode.Cycle);
        toast = Add(root, M(Box(null, "#2A2545", 14, null, 14), 0, 0, 0, 22)); toast.HorizontalAlignment = HA.Center; toast.VerticalAlignment = VA.Bottom; toast.IsHitTestVisible = false;
        PreviewKeyDown += Hotkey; PreviewMouseDown += (_, _) => last = Environment.TickCount64; PreviewMouseWheel += (_, _) => last = Environment.TickCount64;
        Deactivated += (_, _) => { if (shown) Reveal(false); };
        Activated += (_, _) => Pulse();
        Closed += (_, _) => { ticker.Stop(); Wipe(); };
        Gate(); ticker.Tick += (_, _) => Pulse(); ticker.Start();
    }
#if TEST
 void Snap(string file,int width=1040,int height=690){
 root.Measure(new Size(width,height));root.Arrange(new Rect(0,0,width,height));root.UpdateLayout();
 var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bmp.Render(root);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));using var stream=File.Create(file+".png");encoder.Save(stream);}
 static void Check(bool v,[System.Runtime.CompilerServices.CallerLineNumber] int n=0){if(!v)throw new Exception("check failed "+n);}
 static IEnumerable<T> Find<T>(DependencyObject item) where T:DependencyObject{
 if(item is T match)yield return match;
 for(int i=0;i<VisualTreeHelper.GetChildrenCount(item);i++)foreach(var v in Find<T>(VisualTreeHelper.GetChild(item,i)))yield return v;}
 void Hit(string name){
 root.UpdateLayout();
 var b=Find<Button>(overlay.Visibility==V.Visible?overlay:root).First(t=>AutomationProperties.GetName(t)==name);
 b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
 void CheckGroups(){
 var previous=raw.ToArray();var start=rows.Select(a=>a[..3]).ToArray();
 void Rename(string name,string action){
 root.UpdateLayout();Find<TextBox>(overlay).Single(t=>AutomationProperties.GetName(t)=="分组名称").Text=name;Hit(action);}
 Hit("新建分组");Snap("create-group");Rename("  工作  ","创建分组");
 Check(filterGroup=="工作"&&list.Items.Count==0&&groups.Count==1&&raw.AsSpan(0,4).SequenceEqual(grouped));
 var old=File.ReadAllBytes(Directory.GetFiles(Path.Combine(Path.GetDirectoryName(dir),"Backups"),"分组升级前-*.zvault").Single());
 Check(old.SequenceEqual(previous)&&Open(old,key).Accounts.Count==9);
 Hit("新建分组");Rename("工作","创建分组");Check(err.Visibility==V.Visible);Dismiss();
 Hit("切换或管理分组");Hit("筛选 全部账号");Hit("移动到分组");Hit("移至 工作");
 Check(list.Items.Count==1&&GroupOf(selected)=="工作");
 Hit("切换或管理分组");Hit("重命名 工作");Rename("工作账号","保存名称");
 Check(groups.SequenceEqual(new[]{"工作账号"})&&GroupOf(selected)=="工作账号");
 Hit("添加账号  Ctrl + N");Snap("group-add");Check(Find<ComboBox>(overlay).Single().SelectedIndex==1);Dismiss();
 Hit("切换或管理分组");Hit("筛选 全部账号");list.SelectedIndex=1;
 Hit("编辑");Snap("choose-group");Hit("新建分组");
 Find<TextBox>(overlay).Single(t=>AutomationProperties.GetName(t)=="新分组名称").Text="个人";Hit("保存");
 Check(GroupOf(selected)=="个人");Hit("新建分组");Rename("其他","创建分组");
 Gate();Unlock("Abcdefgh12",true,null);Check(groups.SequenceEqual(new[]{"工作账号","个人","其他"}));Check(GroupOf(rows[1])=="个人");
 Snap("group-home");Hit("切换或管理分组");Snap("groups");Hit("筛选 工作账号");
 Snap("group-small",870,525);query.Text="studio";Hit("仅看 2FA");Check(list.Items.Count==1);
 Check(list.FocusVisualStyle==null&&((ListBoxItem)list.SelectedItem).FocusVisualStyle==null);
 Hit("切换或管理分组");Hit("删除分组 工作账号");Snap("group-delete");Hit("确认删除分组");
 Check(filterGroup==""&&list.Items.Count==8&&GroupOf(rows[0])==""&&GroupOf(rows[1])=="个人");
 Gate();Unlock("Abcdefgh12",true,null);Check(groups.Count==2&&rows.Count==9&&groups.Contains("其他"));
 for(int i=0;i<9;i++)Check(rows[i][..3].SequenceEqual(start[i]));
 Hit("编辑");Snap("edit-existing");Find<ComboBox>(overlay).Single().SelectedIndex=2;Hit("保存");Check(GroupOf(rows[0])=="其他");
 Check(list.FocusVisualStyle==null&&list.Items.Cast<ListBoxItem>().All(x=>x.FocusVisualStyle==null&&x.Focusable));
 var originalFile=path;
 File.Copy(originalFile,"windows-fixture.zvault",true);
 if(File.Exists("mac-fixture.zvault")){
 var other=File.ReadAllBytes("mac-fixture.zvault");
 var check=Open(other,Derive("integration-demo",other[4..20]));
 Check(check.Groups.SequenceEqual(groups)&&check.Accounts.Count==rows.Count&&rows.Select((r,i)=>r.SequenceEqual(check.Accounts[i])).All(x=>x));}
 Gate();dir=Path.Combine(Path.GetDirectoryName(dir),"restored");path=Path.Combine(dir,"import.zvault");
 Unlock("Abcdefgh12",false,originalFile);Check(groups.SequenceEqual(new[]{"个人","其他"})&&GroupOf(rows[0])=="其他");
 Editor(true);Snap("master-groups");var inputs=Find<PasswordBox>(overlay).ToArray();
 inputs[0].Password="Abcdefgh12";inputs[1].Password=inputs[2].Password="Demo-Test-999";Hit("保存");
 Gate();Unlock("Demo-Test-999",true,null);Check(groups.Count==2&&GroupOf(rows[1])=="个人");
 for(int i=0;i<9;i++)Check(rows[i][..3].SequenceEqual(start[i]));
 }
 public void Test(){
 Check(Valid("Abcdefgh12")&&Valid("abcdefgh1!")&&!Valid("Abcdefg12")&&!Valid("abcdefgh12")&&Otp("GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ",59)=="287082");
 Snap("create");
 var sampleSalt=RandomNumberGenerator.GetBytes(16);var legacy=Seal(Derive("Abcdefgh12",sampleSalt),sampleSalt,new(){new[]{"demo","模拟",""}},new(),false);Check(Open(legacy,Derive("Abcdefgh12",legacy[4..20])).Accounts[0][1]=="模拟");
 Unlock("Abcdefgh12",false,null);Snap("empty");
 var data=new List<string[]>();foreach(var name in new[]{"Studio@inbox.example","alex@inbox.example","云端笔记","zhang.lin","Kite Design","Oliver_07","maya@work.example","Parker","Elena"})data.Add(new[]{name,"demo-1234!@#",data.Count%3==1?"":"GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ"});
 Save(data);Filter();Snap("home");Check(selected==data[0]&&number.Text.Length==7);
 Reveal(true);Check(fullPassword.Text==selected[1]);hideAt=0;Pulse();Check(fullPassword.Text=="");Snap("compact",870,525);Editor(false);Snap("edit");Dismiss();query.Text="alex";Snap("small",870,530);Check(selected==data[1]);
 query.Text="xyz";Snap("none");query.Clear();Editor(false,true);Snap("new");Dismiss();
 Editor(false,true);Snap("add2");var f=Find<TextBox>(overlay).First(t=>AutomationProperties.GetName(t)=="账号");
 f.Text="example.very.long.account.abcdefghijklmnop@demo.example";
 var fields=Find<PasswordBox>(overlay).ToList();fields[0].Password="sample-long-1-pass-2-3-4-5-6-7-8-9-10-11-12";fields[1].Password="GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";Hit("保存");Check(rows.Count==10);Reveal(true);Snap("long",870,525);
 Hit("编辑");Snap("update");Hit("删除");Snap("delete");Hit("确认删除");Check(rows.Count==9);
 Editor(true);Snap("master");Dismiss();last=Environment.TickCount64-310000;Pulse();Check(key==null);Snap("locked");
 try{Unlock("bad",true,null);throw new Exception();}catch(CryptographicException){}
 Unlock("Abcdefgh12",true,null);Check(rows.Count==9);var sample=raw.ToArray();sample[45]^=1;try{Open(sample,key);throw new Exception();}catch(CryptographicException){}
 CheckGroups();CheckBatch();Save(new());Gate();File.WriteAllText("result.txt","passed");}
#endif
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [STAThread]
    static int Main()
    {
#if TEST
 try{dir=Path.Combine(AppContext.BaseDirectory,"test-"+Guid.NewGuid(),"Data");path=Path.Combine(dir,"fake.zvault");var app=new Application();var w=new Vault();w.Test();return 0;}catch(Exception e){File.WriteAllText("failure.txt",e.ToString());return 2;}
#else
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 15063)) SetProcessDpiAwarenessContext(new IntPtr(-4));
        using var mutex = new Mutex(true, "Local\\ZVaultDesktopOne", out bool first);
        if (!first) { MessageBox.Show("密码库已打开。", "ZVault"); return 1; }
        var app = new Application(); app.Run(new Vault()); return 0;
#endif
    }
}
