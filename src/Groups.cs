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

partial class Vault
{
    Button scope;
    static string GroupLabel(string name) => name == null ? "全部账号" : name == "" ? "未分组" : name;
    static string[] InGroup(string[] row, string name) => string.IsNullOrEmpty(name) ? row[..3] : new[] { row[0], row[1], row[2], name };
    void UpdateScope()
    {
        var label = GroupLabel(filterGroup);
        var line = G("a * a"); Add(line, I("folder", Violet, 18));
        Add(line, M(Tx(label, 14, Ink, true), 9, 0, 9), 1);
        var caret = I("right", Sub, 14); caret.RenderTransformOrigin = new Point(.5, .5); caret.RenderTransform = new RotateTransform(90); Add(line, caret, 2);
        scope.Content = line; scope.ToolTip = label + " · 切换或管理分组";
        scope.HorizontalContentAlignment = HA.Stretch; scope.Padding = new Thickness(11, 0, 11, 0);
        line.Width = 131;
    }
    void SetScope(string name, string[] target = null)
    {
        filterGroup = name; twoOnly = false; filterButton.Background = Brushes.Transparent;
        query.Clear(); Filter(target);
    }
    bool CheckGroup(string name, string old)
    {
        if (!AllowedName(name)) { Error("请输入 1 到 40 个字符，不能使用“全部账号”或“未分组”。"); return false; }
        if (groups.Any(n => n != old && string.Equals(name, n, StringComparison.OrdinalIgnoreCase))) { Error("这个分组名已存在，请换一个名字。"); return false; }
        return true;
    }
    static readonly ControlTemplate ComboStyle = (ControlTemplate)XamlReader.Parse("""
 <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="ComboBox">
 <Grid>
 <ToggleButton Focusable="False" Cursor="Hand" ClickMode="Press" IsChecked="{Binding IsDropDownOpen,Mode=TwoWay,RelativeSource={RelativeSource TemplatedParent}}">
 <ToggleButton.Template><ControlTemplate TargetType="ToggleButton">
 <Border Name="bg" Background="#FBFBFE" CornerRadius="10" BorderThickness="1" BorderBrush="#DCDDEA">
 <Path Data="M0 0 L5 5 L10 0" Stroke="#655D85" StrokeThickness="1.5" HorizontalAlignment="Right" VerticalAlignment="Center" Margin="0,0,15,0"/>
 </Border>
 <ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="bg" Property="BorderBrush" Value="#9480FC"/></Trigger>
 <Trigger Property="IsChecked" Value="True"><Setter TargetName="bg" Property="BorderBrush" Value="#6249DC"/></Trigger></ControlTemplate.Triggers>
 </ControlTemplate></ToggleButton.Template></ToggleButton>
 <TextBlock Text="{TemplateBinding SelectionBoxItem}" IsHitTestVisible="False" Margin="14,0,36,0" TextTrimming="CharacterEllipsis" VerticalAlignment="Center"/>
 <Popup Name="PART_Popup" Placement="Bottom" IsOpen="{TemplateBinding IsDropDownOpen}" AllowsTransparency="True" Focusable="False">
 <Border Background="White" CornerRadius="10" BorderBrush="#DCDDEA" BorderThickness="1" Padding="6" Margin="0,3" Width="{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}" MaxHeight="204">
 <ScrollViewer VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled"><ItemsPresenter KeyboardNavigation.DirectionalNavigation="Contained"/></ScrollViewer>
 </Border></Popup>
 </Grid></ControlTemplate>
 """);
    void GroupField(UIElementCollection box, string current, out ComboBox picker, out TextBox groupInput)
    {
        box.Add(M(Tx("分组", 13.5, Ink, true), 0, 0, 0, 7));
        var grid = G("* a"); box.Add(M(grid, 0, 0, 0, 14));
        var combo = new ComboBox
        {
            Template = ComboStyle,
            ItemsSource = new[] { "未分组" }.Concat(groups).ToList(),
            SelectedIndex = groups.IndexOf(current) + 1,
            FontSize = 14,
            Foreground = C(Ink),
            MaxDropDownHeight = 200,
            Height = 39,
            Padding = new Thickness(9, 4, 9, 4),
            VerticalContentAlignment = VA.Center
        };
        var style = new Style(typeof(ComboBoxItem)); style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(9, 6, 9, 6))); combo.ItemContainerStyle = style;
        AutomationProperties.SetName(combo, "账号分组"); picker = Add(grid, combo);
        var input = new TextBox { MaxLength = 40, Padding = new Thickness(10, 0, 10, 0), BorderBrush = C(Line), VerticalContentAlignment = VA.Center, FontSize = 14, Height = 39, Visibility = V.Collapsed };
        AutomationProperties.SetName(input, "新分组名称"); groupInput = Add(grid, input);
        Button toggle = null;
        toggle = Add(grid, M(Btn("新建分组", "plus", () =>
        {
            bool create = input.Visibility != V.Visible;
            input.Visibility = create ? V.Visible : V.Collapsed; combo.Visibility = create ? V.Collapsed : V.Visible;
            toggle.Content = Tx(create ? "选择已有" : "新建分组", 14, Violet);
            AutomationProperties.SetName(toggle, create ? "选择已有" : "新建分组");
            if (create) input.Focus(); else combo.Focus();
        }, "soft", 39), 9), 1);
    }
    void GroupList(bool move)
    {
        Reveal(false);
        var panel = Modal(move ? "移动到分组" : "账号分组", "folder", Dismiss);
        var body = Col();
        var counts = rows.GroupBy(GroupOf).ToDictionary(g => g.Key, g => g.Count());
        void One(string name)
        {
            var line = G("* a a"); var current = (move ? GroupOf(selected) : filterGroup) == name;
            var text = GroupLabel(name); int count = name == null ? rows.Count : counts.GetValueOrDefault(name);
            var choose = Btn("", null, () =>
            {
                if (move) MoveTo(name, groups); else { Dismiss(); SetScope(name, selected); }
            }, current ? "soft" : "", 44, (move ? "移至 " : "筛选 ") + text);
            choose.Width = double.NaN; choose.ToolTip = text;
            var inside = G("a * a a"); inside.Width = 250;
            Add(inside, I("folder", current ? Violet : Sub, 18));
            Add(inside, M(Tx(text, 14, current ? Violet : Ink, current), 10, 0, 10), 1);
            Add(inside, M(Tx(count.ToString(), 13, Sub), 0, 0, 10), 2); Add(inside, current ? I("ok", Violet, 17) : new Viewbox { Width = 17 }, 3);
            choose.Content = inside; choose.HorizontalAlignment = HA.Left;
            choose.Padding = new Thickness(12, 0, 12, 0);
            if (move) { inside.Width = 349; }
            Add(line, choose);
            if (!move && !string.IsNullOrEmpty(name))
            {
                Add(line, Btn("", "edit", () => GroupName(name, false), "plain", 35, "重命名 " + name), 1);
                Add(line, M(Btn("", "delete", () => RemoveGroup(name), "red", 34, "删除分组 " + name), 4, 0, 6), 2);
            }
            body.Children.Add(M(line, 0, 1, 0, 1));
        }
        if (!move) One(null); One("");
        if (groups.Count > 0) body.Children.Add(M(Divider(), 0, 6, 0, 6));
        foreach (var name in groups) One(name);
        panel.Children.Add(new ScrollViewer { MaxHeight = 280, Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        panel.Children.Add(err);
        var tools = G(move ? "*" : "* *");
        Add(tools, Btn(move ? "新建分组并移入" : "新建分组", "plus", () => GroupName(null, move), "main", 42));
        if (!move) Add(tools, M(Btn("批量分组", "folder", Batch, "soft", 42), 10), 1);
        panel.Children.Add(M(tools, 0, 18));
    }
    void MoveTo(string name, List<string> names)
    {
        if (name == GroupOf(selected)) { Dismiss(); return; }
        var next = rows.ToList(); var moved = InGroup(selected, name); next[next.IndexOf(selected)] = moved;
        Save(next, names); Dismiss(); SetScope(name, moved); Notify("已移至「" + GroupLabel(name) + "」");
    }
    void GroupName(string old, bool move)
    {
        Reveal(false); bool create = old == null;
        var panel = Modal(create ? "新建分组" : "重命名分组", "folder", Dismiss);
        var input = new Field(this, "分组名称", "folder", false); input.Plain.MaxLength = 40; input.Value = old ?? "";
        panel.Children.Add(M(Tx("分组名称", 14, Ink, true), 0, 0, 0, 9)); panel.Children.Add(input.Frame);
        panel.Children.Add(M(Wrap(create ? "例如 工作、个人、常用网站" : "分组中的账号会随名称一起更新。"), 0, 8)); panel.Children.Add(err);
        var ok = Btn(move ? "创建并移入" : create ? "创建分组" : "保存名称", "ok", () =>
        {
            var name = input.Value.Trim(); if (!CheckGroup(name, old)) return;
            var names = groups.ToList(); if (create) names.Add(name); else names[names.IndexOf(old)] = name;
            if (move) { MoveTo(name, names); return; }
            var next = rows.Select(r => !create && GroupOf(r) == old ? InGroup(r, name) : r).ToList();
            var pos = rows.IndexOf(selected);
            Save(next, names); Dismiss(); SetScope(name, pos >= 0 ? next[pos] : null); Notify(create ? "分组已创建" : "分组已重命名");
        }, "main", 40); ok.IsDefault = true;
        var buttons = Row(Btn("取消", null, Dismiss, "border", 40), M(ok, 10)); buttons.HorizontalAlignment = HA.Right; panel.Children.Add(M(buttons, 0, 22));
        Dispatcher.BeginInvoke(new Action(() => { input.Focus(); input.Plain.SelectAll(); }), DispatcherPriority.Input);
    }
    void RemoveGroup(string name)
    {
        var panel = Modal("删除分组", "delete", Dismiss);
        panel.Children.Add(Tx(name, 16, Ink, true));
        int count = rows.Count(a => GroupOf(a) == name);
        panel.Children.Add(M(Wrap(count == 0 ? "此分组为空，确认删除？" : $"此组中的 {count} 个账号会移回「未分组」。密码和 2FA 密钥都会保留。", 14), 0, 10));
        panel.Children.Add(err);
        var yes = Btn("确认删除分组", "delete", () =>
        {
            var data = rows.Select(r => GroupOf(r) == name ? InGroup(r, "") : r).ToList();
            var pos = rows.IndexOf(selected);
            Save(data, groups.Where(n => n != name).ToList()); Dismiss(); SetScope(filterGroup == name ? "" : filterGroup, pos >= 0 ? data[pos] : null); Notify("已删除分组，账号均已保留");
        }, "red", 40);
        var actions = Row(Btn("取消", null, Dismiss, "border", 40), M(yes, 10)); actions.HorizontalAlignment = HA.Right; panel.Children.Add(M(actions, 0, 24));
    }

}
