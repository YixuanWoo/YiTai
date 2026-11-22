// ============================================================
// MainWindow.EditorAnnotations.cs —— 编辑页里的批注：底部留白 + 右侧角标 + 右键菜单
// ============================================================
//
// 这一单解决两件事（董事会 2026-11-22）：
//   (A) 写到很后面时译文区下方始终留约小半页空白，光标停在屏幕中间偏下，
//       不必自己敲空行 —— 只改 TextBox 的底部 Padding，正文一个字不动。
//   (B) 不切预览也能看批注、改正文、处理批注：
//       · 有批注的行在右侧窄边栏亮一个橙色小菱形，悬停即显示该条批注正文；
//       · 编辑页右键可加批注（用当前选区）、改/删光标所在那条、打开本页批注列表；
//       · 「定位」不再强制切预览，直接在编辑页选中并滚到那一行。
//
// 为什么角标放右边独立的窄边栏而不是压在正文上：
//   浮层一旦盖住正文右端就会挡住选中与输入（这两条是硬要求）。
//   边栏是 Grid 里的独立一列，正文列宽度里一个像素都不占它的地方。
//
// 坐标口径（最容易被踩的坑）：
//   批注锚点是归一化偏移（\r\n 只算一个 \n），而 TbxTranslation 里的原始文本
//   常是 \r\n（一个换行两个字符）。喂给 GetRectFromCharacterIndex / SelectionStart
//   之前必须先过 TextIndex.ToRaw，否则每过一个换行差一位，越往后越歪。
// ============================================================

using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using YiTai.Core;

namespace YiTai.App;

public partial class MainWindow
{
    private AnnotationRail? _annRail;
    private bool _editorBadgesPending;
    private bool _editorChromeHookupDone;

    // WPF 的 TextBox 右键会先把选区清掉（Windows 原生编辑器不会这样）：
    // 用户刚框好一段话，右键想"为选中文字加批注"，菜单里却是灰的 —— 这条要自己接住。
    private int _lastSelStart;
    private int _lastSelLength;
    private DateTime _lastSelAt = DateTime.MinValue;

    /// <summary>构造函数里调一次：编辑页的右键菜单、底部留白、角标轨。</summary>
    private void InitEditorAnnotations()
    {
        _annRail = new AnnotationRail(AnnRailCanvas, ShowBadgeMenu);

        // TextBox 默认没有右键菜单（WPF 不像 WinForms 自带）：这里给它一个，打开时现填
        TbxTranslation.ContextMenu = new ContextMenu();
        TbxTranslation.ContextMenuOpening += OnEditorContextMenuOpening;

        // 尺寸一变：底部留白按新高度重算、角标要按新折行重量
        TbxTranslation.SizeChanged += (_, _) =>
        {
            UpdateEditorBottomSpace();
            QueueEditorBadges();
        };

        // 正文一变：角标位置跟着变（留白不重算，高度没变）
        TbxTranslation.TextChanged += (_, _) => QueueEditorBadges();

        // 记一下最近一次非空选区：右键会把它清掉，菜单要靠这份"刚选的那段"续上
        TbxTranslation.SelectionChanged += (_, _) =>
        {
            if (TbxTranslation.SelectionLength > 0)
            {
                _lastSelStart = TbxTranslation.SelectionStart;
                _lastSelLength = TbxTranslation.SelectionLength;
                _lastSelAt = DateTime.Now;
            }
        };

        TbxTranslation.Loaded += (_, _) => HookEditorChrome();
    }

    /// <summary>挂上编辑区滚动器：滚动只平移角标，不重算。</summary>
    private void HookEditorChrome()
    {
        if (!_editorChromeHookupDone)
        {
            if (_editorScroller == null) AttachEditorScroller();   // 行号那边可能还没找过模板
            if (_editorScroller != null)
            {
                _editorScroller.ScrollChanged += OnEditorScrolledForBadges;
                _editorScroller.SizeChanged += (_, _) => UpdateEditorBottomSpace();
                _editorChromeHookupDone = true;
            }
        }

        UpdateEditorBottomSpace();
        QueueEditorBadges();
    }

    private void OnEditorScrolledForBadges(object sender, ScrollChangedEventArgs e)
    {
        if (e.ExtentHeightChange != 0)
        {
            // 正文/留白改了高度：位置可能过期，排一次重建（滚动本身仍然只平移）
            QueueEditorBadges();
            return;
        }

        _annRail?.ScrollTo(e.VerticalOffset);
    }

    // ---------------------------------------------------------------- (A) 底部留白

    /// <summary>
    /// 把译文编辑区的底部 Padding 调到「约小半页」（EditorMetrics）。
    /// 只动 Padding，绝不往正文写空行：字数、进度、批注偏移、行号都不受影响。
    /// 按控件自身高度算（不是内层视口高度）——视口高度本身被 Padding 压短，拿它算会自我压缩。
    /// </summary>
    private void UpdateEditorBottomSpace()
    {
        if (TbxTranslation == null) return;

        double height = TbxTranslation.ActualHeight;
        if (height <= 0) height = ActualHeight * 0.55;   // 还没排出来时给个近似，之后 SizeChanged 会纠正
        if (height <= 0) return;

        double bottom = EditorMetrics.BottomPadding(height);

        // 右栏与行号栏都只画到"正文视口"为止：底部留白那一段必须是干净白的，
        // 不能有号码或菱形飘在空地里（Padding 一压，视口就比控件矮了）。
        // 用 Clip 而不是改高度：裁剪不改布局，号码/角标的坐标口径一个字都不用动。
        double visible = Math.Max(0, height - bottom);
        ClipToHeight(LineNumClip, visible);
        ClipToHeight(AnnRailPanel, visible);

        var pad = TbxTranslation.Padding;
        if (Math.Abs(pad.Bottom - bottom) < 0.5) return;   // 相同就别反复触发重排

        // 上 / 左 / 右保持主题里的 8 / 18 / 14，只换下边
        TbxTranslation.Padding = new Thickness(pad.Left, pad.Top, pad.Right, bottom);
    }

    /// <summary>
    /// 把一列（行号 / 角标）裁到"正文视口"那么高：留白那一段不许有东西。
    /// 只在尺寸真的变了才重设，免得每次都让 WPF 重绘。
    /// </summary>
    private static void ClipToHeight(FrameworkElement element, double visible)
    {
        if (element == null || visible <= 0) return;

        double width = element.ActualWidth;
        if (width <= 0) return;

        var rect = new Rect(0, 0, width, visible);

        if (element.Clip is RectangleGeometry geo && geo.Rect.Width == rect.Width && geo.Rect.Height == rect.Height)
            return;

        element.Clip = new RectangleGeometry(rect);
    }

    // ---------------------------------------------------------------- (B) 角标

    private void QueueEditorBadges()
    {
        if (_editorBadgesPending) return;

        _editorBadgesPending = true;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            _editorBadgesPending = false;
            RebuildEditorBadges();
        }), DispatcherPriority.Loaded);
    }

    /// <summary>按当前批注与排版，重摆右侧窄边栏里的角标。</summary>
    private void RebuildEditorBadges()
    {
        if (_annRail == null) return;

        if (_current == null || _store == null || _previewing)
        {
            _annRail.Clear();
            return;
        }

        var views = CurrentAnnotationViews();
        UpdateAnnotationButton(views.Count);

        TbxTranslation.UpdateLayout();
        double offset = _editorScroller?.VerticalOffset ?? 0;

        string raw = TbxTranslation.Text;
        string norm = AnnotationStore.Normalize(raw);
        var list = new List<AnnotationBadge>();

        foreach (var v in views)
        {
            if (v == null || !v.Anchored) continue;   // 未定位（-1）不画，面板里如实列

            double y = double.NaN;
            double h = 20;

            int rawAt = TextIndex.ToRaw(raw, v.Start);

            if (rawAt >= 0 && raw.Length > 0)
            {
                int probe = Math.Min(rawAt, raw.Length - 1);
                try
                {
                    Rect r = TbxTranslation.GetRectFromCharacterIndex(probe, false);
                    if (!double.IsNaN(r.Y) && r.Height > 2)
                    {
                        y = r.Y + offset;      // 换成"内容坐标"，滚动时整层平移即可
                        h = r.Height;
                    }
                }
                catch (ArgumentOutOfRangeException) { /* 还没排到，退回行号轨的量法 */ }
            }

            // 兜底：正文这一行已经由行号轨按同一套实测摆过位置，直接借它的 Y
            if (double.IsNaN(y) && _editorRail != null)
            {
                int line = LineMap.LineOfOffset(norm, v.Start);
                if (_editorRail.TryGetLineY(line, out double ly, out double lh))
                {
                    y = ly;
                    h = lh;
                }
            }

            if (double.IsNaN(y)) continue;

            list.Add(new AnnotationBadge { Id = v.Item.Id, Body = v.Item.Body ?? "", Y = y, Height = h });
        }

        _annRail.Build(list, offset);
    }

    /// <summary>点角标弹出的菜单：定位 / 改 / 删。</summary>
    private void ShowBadgeMenu(FrameworkElement target, string id)
    {
        if (id.Length == 0) return;

        var menu = new ContextMenu { PlacementTarget = target, Placement = System.Windows.Controls.Primitives.PlacementMode.Left };

        var locate = new MenuItem { Header = "定位这条批注" };
        locate.Click += (_, _) =>
        {
            var v = FindView(id);
            if (v != null) LocateAnnotation(v);
        };
        menu.Items.Add(locate);

        var edit = new MenuItem { Header = "改这条批注…" };
        edit.Click += (_, _) => EditAnnotation(id);
        menu.Items.Add(edit);

        var del = new MenuItem { Header = "删这条批注" };
        del.Click += (_, _) => DeleteAnnotation(id);
        menu.Items.Add(del);

        target.ContextMenu = menu;
        menu.IsOpen = true;
    }

    private AnnotationView? FindView(string id)
    {
        foreach (var v in CurrentAnnotationViews())
            if (v != null && v.Item.Id == id) return v;

        return null;
    }

    // ---------------------------------------------------------------- 编辑页右键菜单

    private void OnEditorContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        var menu = TbxTranslation.ContextMenu;
        if (menu == null) return;

        menu.Items.Clear();
        menu.PlacementTarget = TbxTranslation;

        if (_current == null) return;   // 没打开译文：不给空菜单

        // 右键点在自己刚选中的那段里：把选区还原（原生编辑器就是这个行为），
        // 否则"为选中文字加批注"永远是灰的，功能等于没做。
        bool hasSel = TbxTranslation.SelectionLength > 0;
        if (!hasSel) hasSel = RestoreSelectionAroundClick();

        // 最起码的复制粘贴：原来编辑页连右键菜单都没有，别让加了批注反倒少了基础能力
        menu.Items.Add(CommandItem("复制", ApplicationCommands.Copy, hasSel));
        menu.Items.Add(CommandItem("剪切", ApplicationCommands.Cut, hasSel));
        menu.Items.Add(CommandItem("粘贴", ApplicationCommands.Paste, true));
        menu.Items.Add(CommandItem("全选", ApplicationCommands.SelectAll, TbxTranslation.Text.Length > 0));

        menu.Items.Add(new Separator());

        string idAtCaret = AnnotationIdAtCaret();

        var add = new MenuItem
        {
            Header = hasSel ? "为选中文字加批注…" : "为选中文字加批注…（先在正文里选中文字）",
            IsEnabled = hasSel,
        };
        if (hasSel) add.Click += (_, _) => AddAnnotationForEditor();
        menu.Items.Add(add);

        var edit = new MenuItem
        {
            Header = "改这条批注…",
            IsEnabled = idAtCaret.Length > 0,
        };
        if (idAtCaret.Length > 0) edit.Click += (_, _) => EditAnnotation(idAtCaret);
        menu.Items.Add(edit);

        var del = new MenuItem
        {
            Header = "删这条批注",
            IsEnabled = idAtCaret.Length > 0,
        };
        if (idAtCaret.Length > 0) del.Click += (_, _) => DeleteAnnotation(idAtCaret);
        menu.Items.Add(del);

        menu.Items.Add(new Separator());

        var list = new MenuItem { Header = "本页批注列表…" };
        list.Click += (_, _) => ShowAnnotationPanel();
        menu.Items.Add(list);
    }

    /// <summary>
    /// 右键点在自己刚选中的那段文字里 → 把选区还原（按鼠标位置判断）。
    /// WPF TextBox 右键会清空选区，不还原的话"为选中文字加批注"永远是灰的。
    /// </summary>
    private bool RestoreSelectionAroundClick()
    {
        if (_lastSelLength <= 0) return false;
        if ((DateTime.Now - _lastSelAt).TotalSeconds > 30) return false;   // 太久以前选的，别乱认

        int clicked;
        try
        {
            clicked = TbxTranslation.GetCharacterIndexFromPoint(Mouse.GetPosition(TbxTranslation), true);
        }
        catch (Exception)
        {
            return false;
        }

        int start = _lastSelStart;
        int end = _lastSelStart + _lastSelLength;

        if (clicked < start || clicked > end) return false;   // 点在选区外面：本来就该换个位置加注

        TbxTranslation.Select(start, _lastSelLength);
        return TbxTranslation.SelectionLength > 0;
    }

    private MenuItem CommandItem(string header, ICommand command, bool enabled) => new()
    {
        Header = header,
        Command = command,
        CommandTarget = TbxTranslation,
        IsEnabled = enabled,
    };

    /// <summary>光标（或选区起点）落在哪条批注上；没有就空串。</summary>
    private string AnnotationIdAtCaret()
    {
        if (_current == null) return "";

        int normAt = TextIndex.ToNormalized(TbxTranslation.Text, TbxTranslation.SelectionStart);
        int normEnd = TextIndex.ToNormalized(TbxTranslation.Text, TbxTranslation.SelectionStart + TbxTranslation.SelectionLength);

        foreach (var v in CurrentAnnotationViews())
        {
            if (v == null || !v.Anchored) continue;

            // 光标贴在批注里 / 选区与批注有交叠，都算"这条"
            if (normEnd > v.Start && normAt < v.End) return v.Item.Id;
            if (normEnd == v.Start && normAt == v.Start) return v.Item.Id;
        }

        return "";
    }

    /// <summary>编辑页为当前选区加一条批注（锚点照样是归一化偏移，落盘走 AnnotationStore）。</summary>
    private void AddAnnotationForEditor()
    {
        if (_current == null || _store == null) return;

        int rawStart = TbxTranslation.SelectionStart;
        int rawLen = TbxTranslation.SelectionLength;
        if (rawLen <= 0) { Status("先选中要批注的文字"); return; }

        string raw = TbxTranslation.Text;
        string norm = AnnotationStore.Normalize(raw);

        int s = TextIndex.ToNormalized(raw, rawStart);
        int e = TextIndex.ToNormalized(raw, rawStart + rawLen);
        s = Math.Max(0, Math.Min(norm.Length, s));
        e = Math.Max(0, Math.Min(norm.Length, e));
        if (e <= s) { Status("先选中要批注的文字"); return; }

        string quote = norm.Substring(s, e - s);

        string? body = AnnotationEditorWindow.Ask(this, "加批注", "", quote);
        if (body == null) return;

        var item = AnnotationStore.Create(CurrentAnnotationKey(), s, e, quote, body, DateTime.Now);
        AnnotationStore.Add(_annState, item);
        SaveAnnotations();

        RefreshEditorBadgesNow();
        RefreshPreview();
        RefreshPanelIfOpen();
        Status($"已加批注（本页 {AnnotationStore.ItemsFor(_annState, CurrentAnnotationKey()).Count} 条）");
    }

    /// <summary>改/删之后立刻刷一次角标（不等排队）。</summary>
    private void RefreshEditorBadgesNow()
    {
        _editorBadgesPending = false;
        RebuildEditorBadges();
    }

    // ---------------------------------------------------------------- 编辑页定位

    /// <summary>在编辑页里定位一条批注：选中那几个字，并把它滚到屏幕偏上，不去切预览。</summary>
    private void LocateAnnotationInEditor(AnnotationView view)
    {
        string raw = TbxTranslation.Text;
        int rs = TextIndex.ToRaw(raw, view.Start);
        int re = TextIndex.ToRaw(raw, view.End);

        if (rs < 0 || rs > raw.Length) return;

        int len = Math.Max(0, Math.Min(raw.Length, re) - rs);

        TbxTranslation.Focus();
        TbxTranslation.Select(rs, len);
        TbxTranslation.UpdateLayout();

        double viewport = _editorScroller?.ViewportHeight ?? TbxTranslation.ActualHeight;
        if (_editorScroller != null && viewport > 0)
        {
            double offset = _editorScroller.VerticalOffset;

            try
            {
                Rect r = TbxTranslation.GetRectFromCharacterIndex(rs, false);
                if (!double.IsNaN(r.Y) && r.Height > 2)
                {
                    double target = offset + r.Y - Math.Max(24, viewport * 0.35);
                    double max = Math.Max(0, _editorScroller.ExtentHeight - viewport);
                    _editorScroller.ScrollToVerticalOffset(Math.Clamp(target, 0, max));
                }
            }
            catch (ArgumentOutOfRangeException) { /* 量不到就算了，选中已经落在正文上 */ }
        }

        Status("已定位到批注（编辑页）");
    }
}
