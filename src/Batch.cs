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
    sealed record BatchLine(int Index, string Login, string Origin, string Target, bool Changed);
    sealed class BatchBox : ListBox
    {
        public void Restore(IEnumerable<BatchLine> visible) => SetSelectedItems(visible);
    }
    static readonly ControlTemplate BatchLineStyle = (ControlTemplate)XamlReader.Parse("""
 <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="ListBoxItem">
 <Border Name="row" Margin="0,1" Padding="10,0" Height="43" CornerRadius="8" Background="Transparent" BorderBrush="Transparent" BorderThickness="1">
  <Grid VerticalAlignment="Center">
   <Grid.ColumnDefinitions><ColumnDefinition Width="31"/><ColumnDefinition Width="2*"/><ColumnDefinition Width="*"/><ColumnDefinition Width="26"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions>
   <Border Name="box" Width="17" Height="17" HorizontalAlignment="Left" Background="White" CornerRadius="5" BorderBrush="#C7C9D8" BorderThickness="1.3">
    <Path Name="tick" Data="M1 5L4 8L10 1" Stroke="White" StrokeThickness="1.8" StrokeStartLineCap="Round" StrokeEndLineCap="Round" HorizontalAlignment="Center" VerticalAlignment="Center" Visibility="Collapsed"/>
   </Border>
   <TextBlock Grid.Column="1" Text="{Binding Login}" ToolTip="{Binding Login}" Foreground="#202039" TextTrimming="CharacterEllipsis" Margin="0,0,12,0" FontSize="14" FontWeight="SemiBold"/>
   <TextBlock Grid.Column="2" Text="{Binding Origin}" ToolTip="{Binding Origin}" Foreground="#666981" TextTrimming="CharacterEllipsis" FontSize="13"/>
   <Path Name="arrow" Grid.Column="3" Stroke="#7667CD" StrokeThickness="1.4" Data="M0 5H12 M7 0L12 5L7 10" VerticalAlignment="Center" HorizontalAlignment="Center"/>
   <TextBlock Grid.Column="4" Text="{Binding Target}" ToolTip="{Binding Target}" Foreground="#5E3BD4" TextTrimming="CharacterEllipsis" FontSize="13" FontWeight="SemiBold"/>
  </Grid>
 </Border>
 <ControlTemplate.Triggers>
  <DataTrigger Binding="{Binding Changed}" Value="False"><Setter TargetName="arrow" Property="Visibility" Value="Hidden"/></DataTrigger>
  <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="row" Property="Background" Value="#F5F6FB"/></Trigger>
  <Trigger Property="IsSelected" Value="True"><Setter TargetName="row" Property="Background" Value="#EFECFF"/><Setter TargetName="tick" Property="Visibility" Value="Visible"/><Setter TargetName="box" Property="Background" Value="#664BE1"/><Setter TargetName="box" Property="BorderBrush" Value="#664BE1"/></Trigger>
  <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="row" Property="BorderBrush" Value="#9987F1"/></Trigger>
 </ControlTemplate.Triggers></ControlTemplate>
 """);
    void Batch()
    {
        if (rows.Count == 0) { if (cancelDialog != null) Dismiss(); Notify("请先添加账号"); return; }
        Reveal(false); overlay.Children.Clear(); screen.IsEnabled = false; overlay.Visibility = V.Visible; toast.Visibility = V.Collapsed; err = null;
        var picked = new HashSet<int>();
        var planned = new Dictionary<int, string>();
        var extra = new List<string>();
        var undo = new Stack<(Dictionary<int, string> previous, string created)>();
        var shell = Add(overlay, M(Box(null, White, 19), 18, 18, 18, 18)); shell.MaxWidth = 1110; shell.MaxHeight = 780;
        var sheet = G("*", "a * a"); shell.Child = sheet;
        var header = Add(sheet, M(G("a * a"), 22, 16, 17, 14));
        Add(header, IconTile("folder", Violet, Pale, 38)); Add(header, M(Col(Tx("批量分组", 20, Ink, true), M(Tx("勾选账号后点击目标分组。可分配多批账号，最后统一保存。", 13, Sub), 0, 3)), 13), 1);
        bool discarding = false;
        var content = Add(sheet, G("* 262"), 0, 1);
        var left = Add(content, M(G("*", "a a a *"), 21, 3, 18, 0));
        var searchbar = Add(left, G("* 154"));
        var search = new Field(this, "搜索待分组账号", "find", false); search.Frame.Height = 39; search.Value = query.Text;
        Add(searchbar, search.Frame);
        var hint = Add((Grid)search.Frame.Child, Tx("搜索账号", 13, Sub), 1); hint.IsHitTestVisible = false;
        var clearSearch = Add((Grid)search.Frame.Child, M(Btn("", "close", () => search.Plain.Clear(), "plain", 28, "清空关键词"), 0, 0, 5), 2);
        var source = Add(searchbar, M(new ComboBox
        {
            Template = ComboStyle,
            ItemsSource = new[] { "全部账号", "未分组" }.Concat(groups).ToArray(),
            SelectedIndex = filterGroup == null ? 0 : filterGroup == "" ? 1 : groups.IndexOf(filterGroup) + 2,
            FontSize = 13,
            Height = 39
        }, 10), 1);
        var style = new Style(typeof(ComboBoxItem)); style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 6, 8, 6))); source.ItemContainerStyle = style;
        AutomationProperties.SetName(source, "来源分组");
        var actions = Add(left, M(G("a a * a"), 0, 9, 0, 7), 0, 1);
        var columns = Add(left, M(G("2* * 26 *"), 42, 4, 20, 6), 0, 2);
        Add(columns, Tx("账号", 12.5, Sub)); Add(columns, Tx("原分组", 12.5, Sub), 1); Add(columns, Tx("将移至", 12.5, Sub), 3);
        var pane = Add(left, G(), 0, 3);
        var items = Add(pane, new BatchBox { FocusVisualStyle = null, SelectionMode = SelectionMode.Multiple, BorderThickness = new(0), Background = Brushes.Transparent, Padding = new(0), HorizontalContentAlignment = HA.Stretch });
        var rowStyle = new Style(typeof(ListBoxItem)); rowStyle.Setters.Add(new Setter(Control.TemplateProperty, BatchLineStyle)); rowStyle.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
        rowStyle.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, null));
        items.ItemContainerStyle = rowStyle;
        AutomationProperties.SetName(items, "批量账号列表");
        ScrollViewer.SetHorizontalScrollBarVisibility(items, ScrollBarVisibility.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(items, ScrollBarVisibility.Auto);
        var empty = Add(pane, Mid(Tx("没有匹配的账号", 14, Sub))); empty.IsHitTestVisible = false;
        var sideGrid = G("*", "a a * a a");
        var side = Add(content, M(Box(sideGrid, "#F7F7FD", 14, null, 14), 0, 3, 18, 0), 1);
        Add(sideGrid, Tx("移入分组", 16, Ink, true));
        var count = Add(sideGrid, M(Tx("", 12.5, Sub), 0, 5, 0, 9), 0, 1);
        var targetButtons = Col(); targetButtons.VerticalAlignment = VA.Top;
        var targetScroll = Add(sideGrid, new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = targetButtons }, 0, 2);
        var groupField = new Field(this, "新分组名称", "folder", false); groupField.Frame.Height = 38; groupField.Plain.MaxLength = 40;
        var editor = Add(sideGrid, M(Col(groupField.Frame), 0, 7), 0, 3); editor.Visibility = V.Collapsed;
        var footer = Add(sheet, M(G("* a a"), 23, 14, 19, 17), 0, 2);
        var summary = Add(footer, Tx("", 13.5, Sub));
        List<BatchLine> view = new(); bool rendering = false, onlyChanges = false, onlyPicked = false, onlyTwo = twoOnly;
        int anchor = -1;
        var buttons = new List<Button>();
        Button selectedOnly = null, changedOnly = null, onlyOtp = null, unpick = null, create = null, assignNew = null, back = null, save = null;
        Border confirm = null; TextBlock discardMsg = null; StackPanel confirmButtons = null;
        var all = Add(actions, Btn("全选结果", null, ToggleVisible, "soft", 32, "全选当前结果"));
        selectedOnly = Add(actions, M(Btn("已选", null, () => { onlyPicked = !onlyPicked; onlyChanges = false; Review(); }, "plain", 32, "只看已选"), 4), 1);
        changedOnly = Add(actions, M(Btn("待保存", null, () => { onlyChanges = !onlyChanges; onlyPicked = false; Review(); }, "plain", 32, "只看待保存"), 4), 2); changedOnly.HorizontalAlignment = HA.Left;
        onlyOtp = Add(actions, Btn("2FA", "code", () => { onlyTwo = !onlyTwo; Refresh(); }, "plain", 32, "仅看 2FA"), 3);
        unpick = Add(sideGrid, Btn("清空勾选", null, () => { picked.Clear(); onlyPicked = false; Refresh(); }, "plain", 30), 1); unpick.HorizontalAlignment = HA.Right; unpick.VerticalAlignment = VA.Top; unpick.Padding = new Thickness(3, 0, 3, 0);
        create = Add(sideGrid, M(Btn("新建分组并移入", "plus", () => SetEditor(true), "border", 39), 0, 9), 0, 4);
        var controls = G("a *"); editor.Children.Add(M(controls, 0, 6));
        Add(controls, Btn("取消", null, () => SetEditor(false), "plain", 33, "取消新建分组"));
        assignNew = Add(controls, Btn("创建并移入", null, () => Assign(groupField.Value.Trim(), true), "main", 33), 1);
        back = Add(footer, M(Btn("撤销上次", null, Undo, "border", 39), 8, 0, 9), 1);
        save = Add(footer, Btn("保存移动", "ok", Commit, "main", 40), 2);
        var closer = Add(header, Btn("", "close", Cancel, "plain", 35, "退出批量分组"), 2);
        confirm = Add(sheet, Box(null, "#800E112B", 19)); Grid.SetRowSpan(confirm, 3); confirm.Visibility = V.Collapsed;
        discardMsg = Tx("", 14, Sub); confirmButtons = Row(Btn("继续整理", null, Keep, "border", 40), M(Btn("放弃更改", null, Dismiss, "red", 40), 10)); confirmButtons.HorizontalAlignment = HA.Right;
        confirm.Child = Mid(Box(Col(Tx("放弃本次分组？", 19, Ink, true), M(discardMsg, 0, 13, 0, 24), confirmButtons), White, 16, null, 25));
        void Keep() { discarding = false; confirm.Visibility = V.Collapsed; content.IsEnabled = header.IsEnabled = footer.IsEnabled = true; items.Focus(); }
        void Cancel()
        {
            if (discarding) { Keep(); return; }
            if (editor.Visibility == V.Visible) { SetEditor(false); return; }
            if (planned.Count == 0) { Dismiss(); return; }
            discarding = true; content.IsEnabled = header.IsEnabled = footer.IsEnabled = false;
            discardMsg.Text = $"有 {planned.Count} 个账号的分组调整尚未保存。"; confirm.Visibility = V.Visible; ((Button)confirmButtons.Children[0]).Focus();
        }
        cancelDialog = Cancel;
        void SetEditor(bool open)
        {
            create.Visibility = open ? V.Collapsed : V.Visible; editor.Visibility = open ? V.Visible : V.Collapsed;
            if (open) { groupField.Value = ""; groupField.Focus(); } else items.Focus();
            Update();
        }
        void Update()
        {
            int visibleCount = items.SelectedItems.Count;
            bool full = view.Count > 0 && visibleCount == view.Count;
            count.Text = $"已选 {picked.Count} 个账号"; count.Foreground = C(picked.Count > 0 ? Violet : Sub);
            all.IsEnabled = view.Count > 0; all.Content = Tx((full ? "取消全选" : "全选") + " " + view.Count, 13, Violet, true);
            selectedOnly.Content = Tx("已选 " + picked.Count, 13, onlyPicked ? Violet : Sub); selectedOnly.Background = C(onlyPicked ? Pale : None);
            changedOnly.Content = Tx("待保存 " + planned.Count, 13, onlyChanges ? Violet : Sub); changedOnly.Background = C(onlyChanges ? Pale : None);
            onlyOtp.Background = C(onlyTwo ? Pale : None);
            foreach (var button in buttons) button.IsEnabled = picked.Count > 0;
            create.IsEnabled = unpick.IsEnabled = assignNew.IsEnabled = picked.Count > 0;
            back.IsEnabled = undo.Count > 0; save.IsEnabled = planned.Count > 0 && picked.Count == 0;
            save.Content = Row(I("ok", White, 17), M(Tx("保存移动 (" + planned.Count + ")", 14, White, true), 6));
            summary.Foreground = C(Sub); summary.ToolTip = null;
            if (picked.Count > 0)
            {
                int hidden = picked.Count - visibleCount;
                summary.Text = (hidden > 0 ? $"已选 {picked.Count} 项，其中 {hidden} 项不在当前结果中。" : $"已选 {picked.Count} 项。") + "请选择右侧分组。";
            }
            else if (planned.Count > 0)
            {
                var totals = planned.Values.GroupBy(x => x).Select(g => GroupLabel(g.Key) + " × " + g.Count());
                summary.Text = "待移动  ·  " + string.Join("     ", totals); summary.ToolTip = summary.Text; summary.Foreground = C(Violet);
            }
            else summary.Text = "可跨组勾选，按住 Shift 连选。";
        }
        void Warn(string s) { summary.Foreground = C(Red); summary.Text = s; summary.ToolTip = s; }
        void Targets()
        {
            buttons.Clear(); targetButtons.Children.Clear();
            var totals = planned.Values.GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
            foreach (var target in new[] { "" }.Concat(groups).Concat(extra))
            {
                var name = GroupLabel(target); var n = totals.GetValueOrDefault(target);
                var b = Btn("", null, () => Assign(target, false), n > 0 ? "soft" : "", 39, "移至 " + name); b.Width = double.NaN; b.HorizontalAlignment = HA.Stretch;
                var row = G("a * a"); row.Width = 179;
                Add(row, I("folder", n > 0 ? Violet : Sub, 17)); Add(row, M(Tx(name, 13.5, n > 0 ? Violet : Ink, true), 8, 0, 6), 1);
                if (n > 0) Add(row, Tx("+" + n, 13, Violet, true), 2); else Add(row, I("right", "#8786A2", 14), 2);
                b.Content = row; b.ToolTip = "移至 " + name; buttons.Add(b); targetButtons.Children.Add(M(b, 0, 1, 0, 1));
            }
        }
        void Review()
        {
            if (onlyPicked || onlyChanges) { onlyTwo = false; source.SelectedIndex = 0; search.Value = ""; }
            Refresh();
        }
        void Refresh()
        {
            rendering = true; anchor = -1;
            var term = search.Value.Trim(); hint.Visibility = search.Value.Length == 0 ? V.Visible : V.Collapsed; clearSearch.Visibility = search.Value.Length > 0 ? V.Visible : V.Collapsed;
            string src = source.SelectedIndex <= 0 ? null : source.SelectedIndex == 1 ? "" : groups[source.SelectedIndex - 2];
            view = new();
            for (int j = 0; j < rows.Count; j++)
            {
                var a = rows[j]; var original = GroupOf(a);
                if ((src != null && src != original) || (onlyTwo && a[2] == "") || !a[0].Contains(term, StringComparison.OrdinalIgnoreCase) || (onlyPicked && !picked.Contains(j)) || (onlyChanges && !planned.ContainsKey(j))) continue;
                bool changed = planned.TryGetValue(j, out var dest);
                view.Add(new(j, a[0], GroupLabel(original), changed ? GroupLabel(dest) : "", changed));
            }
            items.ItemsSource = view; items.Restore(view.Where(x => picked.Contains(x.Index))); rendering = false;
            empty.Visibility = view.Count == 0 ? V.Visible : V.Collapsed; Update();
        }
        void ToggleVisible() { if (view.Count > 0 && items.SelectedItems.Count == view.Count) items.UnselectAll(); else items.SelectAll(); }
        void Assign(string target, bool isNew)
        {
            if (picked.Count == 0) return;
            if (isNew)
            {
                if (!AllowedName(target)) { Warn("请输入 1 到 40 个字符，不能使用系统分组名。"); return; }
                if (groups.Concat(extra).Contains(target, StringComparer.OrdinalIgnoreCase)) { Warn("分组已存在，请直接点击对应分组。"); return; }
            }
            var previous = new Dictionary<int, string>();
            foreach (var i in picked)
            {
                string current = planned.GetValueOrDefault(i) ?? GroupOf(rows[i]); if (current == target) continue;
                previous[i] = current;
                if (target == GroupOf(rows[i])) planned.Remove(i); else planned[i] = target;
            }
            if (previous.Count > 0) undo.Push((previous, isNew ? target : null));
            if (isNew) extra.Add(target);
            picked.Clear(); onlyPicked = false; SetEditor(false); Targets(); Refresh();
            if (previous.Count == 0) Warn("所选账号已在该分组，无需移动。");
        }
        void Undo()
        {
            if (!undo.TryPop(out var lastStep)) return;
            foreach (var (i, prior) in lastStep.previous) { if (prior == GroupOf(rows[i])) planned.Remove(i); else planned[i] = prior; }
            if (lastStep.created != null) extra.Remove(lastStep.created);
            if (planned.Count == 0) onlyChanges = false;
            Targets(); Refresh();
        }
        void Commit()
        {
            if (planned.Count == 0 || picked.Count != 0) return;
            var names = groups.Concat(extra.Where(name => planned.ContainsValue(name))).ToList();
            var next = rows.ToList();
            foreach (var (index, destination) in planned) next[index] = InGroup(rows[index], destination);
            Save(next, names);
            int first = planned.Keys.Min(); var dest = planned.Values.Distinct().Take(2).ToArray();
            Dismiss(); SetScope(dest.Length == 1 ? dest[0] : null, next[first]); Notify($"已移动 {planned.Count} 个账号");
        }
        items.SelectionChanged += (_, e) =>
        {
            if (rendering) return;
            foreach (BatchLine r in e.RemovedItems) picked.Remove(r.Index);
            foreach (BatchLine r in e.AddedItems) picked.Add(r.Index);
            Update();
        };
        items.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (ItemsControl.ContainerFromElement(items, e.OriginalSource as DependencyObject) is not ListBoxItem item) return;
            int j = items.ItemContainerGenerator.IndexFromContainer(item); if (j < 0) return;
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) && anchor >= 0)
            {
                var next = items.SelectedItems.Cast<BatchLine>().ToHashSet();
                foreach (var row in view.GetRange(Math.Min(j, anchor), Math.Abs(j - anchor) + 1)) next.Add(row);
                items.Restore(next); item.Focus(); e.Handled = true;
            }
            else anchor = j;
        };
        source.SelectionChanged += (_, _) => Refresh(); search.Changed = Refresh;
        groupField.Plain.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { Run(() => Assign(groupField.Value.Trim(), true)); e.Handled = true; } };
        shell.PreviewKeyDown += (_, e) =>
        {
            if (discarding || Keyboard.Modifiers != ModifierKeys.Control) return;
            if (e.Key == Key.K) { search.Focus(); search.Plain.SelectAll(); e.Handled = true; }
            if (e.Key == Key.A && Keyboard.FocusedElement is not TextBox) { items.SelectAll(); e.Handled = true; }
            if (e.Key == Key.Z && Keyboard.FocusedElement is not TextBox) { Undo(); e.Handled = true; }
        };
        Targets(); Refresh(); items.Focus();
    }

#if TEST
 void CheckBatch(){
 var originals=rows.Select(a=>a.ToArray()).ToList();
 void OpenBatch(){Hit("批量分组");Snap("batch-start");}
 BatchBox ItemList()=>Find<BatchBox>(overlay).Single();
 TextBox Input(string text)=>Find<TextBox>(overlay).Single(x=>AutomationProperties.GetName(x)==text);
 void FindLogin(string s){Input("搜索待分组账号").Text=s;}
 void Pick(int i){var l=ItemList();l.SelectedItems.Add(l.Items.Cast<BatchLine>().Single(x=>x.Index==i));}
 void Source(int i){Find<ComboBox>(overlay).Single().SelectedIndex=i;}
 OpenBatch();Pick(0);Pick(2);
 Check(ItemList().FocusVisualStyle==null&&((ListBoxItem)ItemList().ItemContainerGenerator.ContainerFromIndex(0)).FocusVisualStyle==null);
 FindLogin("alex");Hit("全选当前结果");Snap("batch-hidden");
 Hit("只看已选");Check(ItemList().Items.Count==3&&ItemList().SelectedItems.Count==3);Hit("只看已选");
 Hit("移至 个人");Check(raw.SequenceEqual(File.ReadAllBytes(path)));
 FindLogin("");Source(1);Pick(4);Pick(5);
 Hit("新建分组并移入");Input("新分组名称").Text="个人";Hit("创建并移入");Check(groups.Count==2);Snap("batch-new",870,525);
 Input("新分组名称").Text="工作";Hit("创建并移入");Hit("撤销上次");
 Source(0);Pick(3);Pick(4);Hit("新建分组并移入");Input("新分组名称").Text="工作";Hit("创建并移入");
 Pick(6);Pick(7);Snap("batch");Snap("batch-small",870,525);Hit("清空勾选");Source(1);Hit("只看待保存");
 Check(ItemList().Items.Count==4);Snap("batch-review");
 Hit("退出批量分组");Hit("继续整理");Hit("保存移动");
 Check(groups.Contains("工作"));Check(GroupOf(rows[0])=="个人"&&GroupOf(rows[2])=="个人"&&GroupOf(rows[3])=="工作"&&GroupOf(rows[4])=="工作");
 Gate();Unlock("Demo-Test-999",true,null);
 for(int i=0;i<rows.Count;i++){
 Check(originals[i][..3].SequenceEqual(rows[i][..3]));
 if(!new[]{0,2,3,4}.Contains(i))Check(originals[i].SequenceEqual(rows[i]));}
 var before=raw.ToArray();OpenBatch();Hit("全选当前结果");Hit("移至 未分组");Hit("退出批量分组");Hit("放弃更改");Check(before.SequenceEqual(File.ReadAllBytes(path)));
 var dup=rows.ToList();dup.Add(new[]{rows[0][0],"different-password",""});Save(dup);Filter();
 OpenBatch();FindLogin(rows[0][0]);Check(ItemList().Items.Count==2);Pick(0);Hit("移至 未分组");Hit("保存移动");
 Check(GroupOf(rows[0])==""&&rows[^1].SequenceEqual(dup[^1])&&rows[0][1]==originals[0][1]);
 OpenBatch();Hit("全选当前结果");Hit("移至 工作");last=Environment.TickCount64-310000;Pulse();Check(key==null);Unlock("Demo-Test-999",true,null);Check(GroupOf(rows[0])=="");
 }
#endif

}
