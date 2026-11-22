// ============================================================
// TextIndex.cs —— 归一化偏移（\n）与 TextBox 原始索引（\r\n）之间的折算
// ============================================================
//
// 为什么单独拎出来：
//   批注锚点、进度条、行号用的是"归一化原文"（AnnotationStore.Normalize：
//   \r\n 与裸 \r 都算一个 \n）的字符偏移；而 TextBox 里躺着的原始文本
//   常常是 \r\n —— 一个换行占两个字符。
//   直接把归一化偏移喂给 GetRectFromCharacterIndex / SelectionStart，
//   每过一个换行就少算一位，越往后错得越多（第 N 行起整排漂一格）。
//
// 所以这里只做一件事：同一份文本的两种坐标互相折算，逐段数换行，不猜。
// 纯函数、零界面依赖，冒烟测试直接钉住（第 28 节）。
//
// 边界约定（必须与调用方一致）：
//   · 位置落在 \r 与 \n 之间（半个换行）时，按"这一对还没整体过去"算，
//     折算回归一化仍停在换行符之前 —— 半格位置在正文里本来就没有对应的字。
// ============================================================

using System;

namespace YiTai.Core;

public static class TextIndex
{
    /// <summary>
    /// 归一化偏移 → TextBox 原始索引。
    /// normalizedOffset 是"\r\n 只算一个字符"坐标系里的位置；返回值是原始文本里的下标。
    /// 越界时给 0 或 raw.Length（调用方不必自己夹）。
    /// </summary>
    public static int ToRaw(string raw, int normalizedOffset)
    {
        if (raw == null || raw.Length == 0 || normalizedOffset <= 0) return 0;

        int n = 0;
        int i = 0;

        while (i < raw.Length)
        {
            if (n >= normalizedOffset) return i;

            if (raw[i] == '\r' && i + 1 < raw.Length && raw[i + 1] == '\n') i += 2;   // 一对 \r\n = 一个 \n
            else i += 1;                                                              // 裸 \r 或普通字符

            n++;
        }

        return raw.Length;
    }

    /// <summary>
    /// TextBox 原始索引 → 归一化偏移。半格（\r 与 \n 之间）算在换行符之前。
    /// </summary>
    public static int ToNormalized(string raw, int rawOffset)
    {
        if (raw == null || raw.Length == 0 || rawOffset <= 0) return 0;

        int n = 0;
        int i = 0;

        while (i < raw.Length && i < rawOffset)
        {
            if (raw[i] == '\r' && i + 1 < raw.Length && raw[i + 1] == '\n')
            {
                if (i + 1 >= rawOffset) return n;   // 停在 \r 与 \n 之间：这对还没过去
                i += 2;
            }
            else
            {
                i += 1;
            }

            n++;
        }

        return n;
    }

    /// <summary>原始文本里从 rawOffset 起、长 rawLength 的一截，折算成归一化区间（半开）。</summary>
    public static (int Start, int End) ToNormalizedRange(string raw, int rawStart, int rawLength)
    {
        int s = ToNormalized(raw, rawStart);
        int e = ToNormalized(raw, rawStart + Math.Max(0, rawLength));
        return e > s ? (s, e) : (s, s);
    }
}
