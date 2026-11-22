// ============================================================
// AnnotationRail.cs —— 编辑页右侧的批注角标窄边栏
// ============================================================
//
// 编辑页是原生 TextBox：Span / ToolTip / 行内标记一样都塞不进去
// （这也是批注原来只能待在预览页的根因）。所以这里不碰正文一个字，
// 只在正文右边一格**固定的窄边栏**里画角标：
//
//   · 每条已定位的批注一个小菱形 ◆，Y 与该批注所在那一行对齐；
//   · 悬停 → ToolTip 显示这条批注的正文（不用点开、不用切预览）；
//   · 点一下 → 弹出"改 / 删 / 定位"的小菜单。
//
// 为什么是固定边栏而不是压在正文上的浮层：
//   浮层一旦盖住正文右端，就会挡住选中和输入（董事会要求"不挡选中、不挡输入"）。
//   单独占一格窄边栏（正文列之外），角标再显眼也不可能压到字上。
//
// 坐标怎么来（照抄 LineNumRail 的做法，避免重算踩坑）：
//   Build 时拿到的是"内容坐标"（视口 Y + 当时的滚动偏移）；滚动时整层平移，
//   不重算 —— TextBox 的排版不因滚动改变，内容坐标是稳定的。
//   Canvas 自己不开 ClipToBounds（它按局部坐标裁，平移后会把号裁掉），
//   裁剪交给外面那层 Border。
// ============================================================

using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace YiTai.App;

/// <summary>一条要摆到边栏上的角标：Id / 正文 / 内容坐标 Y 与所在行高。</summary>
public sealed class AnnotationBadge
{
    public string Id = "";
    public string Body = "";
    public double Y;        // 内容坐标（已含滚动偏移）
    public double Height = 20;
}

public sealed class AnnotationRail
{
    private const double BadgeWidth = 18;
    private const double BadgeGap = 2;

    private readonly Canvas _canvas;
    private readonly TranslateTransform _shift = new();
    private readonly Action<FrameworkElement, string> _onClick;

    private static readonly Brush Fg = Frozen(Color.FromRgb(0xC2, 0x41, 0x0C));          // 与正文批注同色
    private static readonly Brush Bg = Frozen(Color.FromArgb(0x22, 0xC2, 0x41, 0x0C));   // 极浅底，显眼但不刺
    private static readonly Brush BgHover = Frozen(Color.FromArgb(0x66, 0xC2, 0x41, 0x0C));
    private static readonly Brush Line = Frozen(Color.FromArgb(0x88, 0xC2, 0x41, 0x0C));

    public AnnotationRail(Canvas canvas, Action<FrameworkElement, string> onClick)
    {
        _canvas = canvas;
        _onClick = onClick;
        _canvas.RenderTransform = _shift;   // 平移整层，不逐个改 Top
    }

    public int Count => _canvas.Children.Count;

    public void Clear()
    {
        _canvas.Children.Clear();
    }

    /// <summary>重建角标。Y 必须是内容坐标（视口 Y + 当时的滚动偏移）。</summary>
    public void Build(IReadOnlyList<AnnotationBadge> badges, double offset)
    {
        _canvas.Children.Clear();

        double width = _canvas.ActualWidth > 0 ? _canvas.ActualWidth : 22;
        double left = Math.Max(0, width - BadgeWidth - BadgeGap);

        // 同一行有多条批注时往下错开一点（不然几个角标叠在一起只点得到最上面那个）
        var lastYByLine = new Dictionary<int, int>();

        for (int i = 0; i < badges.Count; i++)
        {
            var item = badges[i];
            if (item == null || item.Id.Length == 0) continue;

            int lineKey = (int)Math.Round(item.Y / 4);          // 4px 以内算同一行
            int stacked = lastYByLine.TryGetValue(lineKey, out int k) ? k : 0;
            lastYByLine[lineKey] = stacked + 1;

            double top = item.Y + stacked * 16;
            double height = Math.Max(18, Math.Min(item.Height, 26));

            _canvas.Children.Add(MakeBadge(item, left, top, height));
        }

        _shift.Y = -offset;
    }

    /// <summary>滚动：只平移，不重算（内容坐标不随滚动改变）。</summary>
    public void ScrollTo(double offset) => _shift.Y = -offset;

    private Border MakeBadge(AnnotationBadge item, double left, double top, double height)
    {
        var dot = new TextBlock
        {
            Text = "◆",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = Fg,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,      // 命中归外面的 Border，避免 ToolTip 挂在错层
        };

        var badge = new Border
        {
            Width = BadgeWidth,
            Height = height,
            CornerRadius = new CornerRadius(3),
            Background = Bg,
            BorderThickness = new Thickness(1),
            BorderBrush = Line,
            Child = dot,
            Cursor = Cursors.Hand,
            Tag = item.Id,
            ToolTip = BuildTip(item.Body),
        };

        badge.MouseEnter += (_, _) => badge.Background = BgHover;
        badge.MouseLeave += (_, _) => badge.Background = Bg;

        // 左键点角标 → 交给主窗口弹"改 / 删 / 定位"
        badge.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            _onClick?.Invoke(badge, item.Id);
        };

        Canvas.SetLeft(badge, left);
        Canvas.SetTop(badge, top);
        return badge;
    }

    /// <summary>角标的悬停提示：正文太长也不横着跑出屏幕（320px 折行）。</summary>
    private static ToolTip BuildTip(string body)
    {
        var text = new TextBlock
        {
            Text = body ?? "",
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 320,
            FontFamily = new FontFamily("Microsoft YaHei"),
            FontSize = 12,
        };

        return new ToolTip
        {
            Content = text,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Left,
        };
    }

    private static Brush Frozen(Color color)
    {
        var b = new SolidColorBrush(color);
        b.Freeze();
        return b;
    }
}
