// ============================================================
// EditorMetrics.cs —— 译文编辑页的几何口径（纯数字，零界面依赖）
// ============================================================
//
// 只有一条规矩：正文最后一行之后要留出"小半页"空白，让光标停在屏幕中间偏下，
// 不必自己敲空行去顶（董事会 2026-11-22）。
//
// ★ 口径（T-c819e5d1 返工后）：这个数现在是「文末真实可滚的余量」，不是从视口里挖的一块。
//   编辑页的滚动主体改成**外层 ScrollViewer**，TextBox 随内容长高、自己不滚，
//   底部 Padding 因此计入内容高度 / ExtentHeight —— 留白是多出来的一段可滚动内容。
//   上一版把同一个数写进「固定高度 TextBox 的底部 Padding」，那是把内层视口挖短
//   （实测 500px 控件设 225px 后内层视口 490→265、ExtentHeight 4591.1 一点没变，
//   下半屏因此成了永久白带）。同一个常量，两种语义，差别就在"谁来滚"。
//
// 为什么按「外层滚动器的可视高度」算，而不是按 TextBox 自身高度：
//   TextBox 现在会随内容长到几千像素，拿它算会得出荒唐的留白；
//   可滚余量本来就该按"看得见多高一屏"来给，所以量 ViewportHeight。
//   （由于 Padding 不再压缩视口，这个输入不会自我相关，也就不会像上一版那样收敛。）
// ============================================================

using System;

namespace YiTai.Core;

public static class EditorMetrics
{
    /// <summary>末尾留白占编辑区可视高度的比例（约小半页）。</summary>
    public const double BottomBlankRatio = 0.45;

    /// <summary>末尾可滚余量的下限（像素）—— 窗口矮时也要给一小块。</summary>
    public const double BottomBlankMin = 200;

    /// <summary>可视区至少还要留给正文这么多高，免得窗口很矮时一屏全是留白。</summary>
    public const double TextViewportMin = 160;

    /// <summary>
    /// 按编辑区**外层滚动器的可视高度**算出文末可滚余量（写进 TextBox 底部 Padding）。
    /// 比例 45%、下限 200px，且保证一屏至少还剩 160px 给正文；非有限值给下限。
    /// </summary>
    public static double BottomPadding(double viewportHeight)
    {
        if (double.IsNaN(viewportHeight) || double.IsInfinity(viewportHeight) || viewportHeight <= 0)
            return BottomBlankMin;

        double want = Math.Max(BottomBlankMin, viewportHeight * BottomBlankRatio);
        double cap = Math.Max(0, viewportHeight - TextViewportMin);

        return Math.Max(0, Math.Min(want, cap));
    }
}
