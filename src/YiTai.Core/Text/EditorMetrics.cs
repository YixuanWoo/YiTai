// ============================================================
// EditorMetrics.cs —— 译文编辑页的几何口径（纯数字，零界面依赖）
// ============================================================
//
// 只有一条规矩：正文最后一行之后要留出"小半页"空白，让光标停在屏幕中间偏下，
// 不必自己敲空行去顶（董事会 2026-11-22）。
//
// 为什么是 Padding 而不是别的：
//   编辑页是原生 TextBox，底部 Padding 会把内层 ScrollViewer 的可视区压短、
//   Padding 那一段在控件底部留白 —— 正文字符序列一个字都不动（字数、进度、
//   批注偏移、行号全不受影响）。写尾随空行会改正文与锚点，绝对不行。
//   （实测：Window 里 TextBox 高度固定时，底部 Padding 越大，内层视口越矮、
//   控件底部留白越多；光标在末尾时正好落在视口底边，下方就是那截留白。）
//
// 为什么按"控件高度"而不是"滚动视口高度"算：
//   视口高度 = 控件高度 − 底部 Padding，拿它算会自我压缩（45% 会收敛成 31%）。
//   按控件高度算才是稳定的"小半页"。
// ============================================================

using System;

namespace YiTai.Core;

public static class EditorMetrics
{
    /// <summary>末尾留白占编辑区高度的比例（约小半页）。</summary>
    public const double BottomBlankRatio = 0.45;

    /// <summary>末尾留白下限（像素）—— 窗口矮时也要给一小块。</summary>
    public const double BottomBlankMin = 200;

    /// <summary>正文视口至少保留这么高，免得窗口很矮时正文被留白挤没。</summary>
    public const double TextViewportMin = 160;

    /// <summary>
    /// 按编辑区（TextBox 控件）高度算出底部 Padding。
    /// 比例 45%、下限 200px，且保证正文视口至少 160px；非有限值给下限。
    /// </summary>
    public static double BottomPadding(double editorHeight)
    {
        if (double.IsNaN(editorHeight) || double.IsInfinity(editorHeight) || editorHeight <= 0)
            return BottomBlankMin;

        double want = Math.Max(BottomBlankMin, editorHeight * BottomBlankRatio);
        double cap = Math.Max(0, editorHeight - TextViewportMin);

        return Math.Max(0, Math.Min(want, cap));
    }
}
