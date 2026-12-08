// ============================================================
// PaneOrder.cs —— 「这一排怎么排」的纯数学（没有界面）
// ============================================================
//
// 一排里有两类东西：
//   · 对照栏（资料 / PDF / 浏览器）：_panes 里一个个文件或网址，顺序就是数组顺序；
//   · 译文栏：只有一栏，位置记成 TransIndex —— 它前面有几个对照栏。
//
//   TransIndex = 0            → 译文栏在最左
//   TransIndex = paneCount    → 译文栏在最右（老版本就是这个位置，-1 也归到这里）
//
// 于是「组合顺序」就是长度 paneCount+1 的一串格子：
//   格子里的 -1 表示译文栏，>=0 的数字表示 _panes 的第几项。
//   例：3 个对照栏、译文栏在中间 → [0, -1, 1, 2]
//
// 为什么把这套数学单独拎出来：换位是「算得对不对」而不是「画得对不对」，
// 放在 Core 里不开窗口就能断言；界面只负责照这份顺序摆列。
// ============================================================

using System;
using System.Collections.Generic;

namespace YiTai.Core;

public static class PaneOrder
{
    /// <summary>
    /// 把记下来的译文栏位置收进合法范围：0..paneCount；-1（老工程没这个字段）与越界都归成末尾。
    /// 末尾 = paneCount，也就是"译文栏在最右"——老用户升级后位置不变靠的就是这一条。
    /// </summary>
    public static int Normalize(int transIndex, int paneCount)
    {
        if (paneCount < 0) paneCount = 0;
        if (transIndex < 0) return paneCount;      // 没记过 / -1 → 末尾（老工程升级后不变位置）
        if (transIndex > paneCount) return paneCount;
        return transIndex;
    }

    /// <summary>
    /// 整排的组合顺序：长度 paneCount+1，-1 = 译文栏，>=0 = 对照栏下标（从 0 起，依次往后）。
    /// </summary>
    public static List<int> Compose(int transIndex, int paneCount)
    {
        if (paneCount < 0) paneCount = 0;

        int at = Normalize(transIndex, paneCount);
        var list = new List<int>(paneCount + 1);

        int pane = 0;
        for (int slot = 0; slot <= paneCount; slot++)
        {
            if (slot == at) list.Add(-1);
            else list.Add(pane++);
        }

        return list;
    }

    /// <summary>
    /// 把 <paramref name="from"/> 那一格的元素挪 <paramref name="delta"/> 格（正数往后、负数往前）。
    /// 落点越界就原样返回 —— "到边界就不动"是这套换位的唯一越界口径，不夹到边上。
    /// 返回新表，不改入参（界面拿它算完再决定要不要重建，失败时不留半截改动）。
    /// </summary>
    public static List<int> Move(List<int>? order, int from, int delta)
    {
        var copy = order == null ? new List<int>() : new List<int>(order);

        if (order == null || delta == 0) return copy;
        if (from < 0 || from >= order.Count) return copy;

        int to = from + delta;
        if (to < 0 || to >= order.Count) return copy;

        int v = copy[from];
        copy.RemoveAt(from);
        copy.Insert(to, v);
        return copy;
    }

    /// <summary>组合顺序里译文栏在第几格；没有译文栏（正常不会有）时给 -1。</summary>
    public static int IndexOfTrans(List<int>? order)
        => order == null ? -1 : order.IndexOf(-1);
}
