// ============================================================
// WebAddress.cs —— 地址栏那一行字怎么变成网址（纯字符串，不联网）
// ============================================================
//
// 规矩只有三条（够用就好，这里不做搜索引擎）：
//   1. 带 scheme 的（http:// https:// file://）照用；
//   2. 没有 scheme、但里面有「.」的裸域名/裸路径（example.com、a.b/c）→ 补 https://；
//   3. 其余（"你好"、"hello world"、"随便写点什么"）→ 返回空串，
//      由界面提示「输入完整网址，例如 https://example.com」。
//
// 不做的：不当搜索框（那要接一家搜索服务，等于给这个软件加一个外部门户）；
//           不猜 .com（猜错比不猜更烦人）。
// ============================================================

using System;

namespace YiTai.Core;

public static class WebAddress
{
    /// <summary>地址栏原文 → 能导航的网址；折不出来给空串（调用方负责提示，不抛异常）。</summary>
    public static string Normalize(string? raw)
    {
        string s = (raw ?? "").Trim();
        if (s.Length == 0) return "";

        // 中间有空格：一定是把一句话贴进来了，不当网址用
        if (s.Contains(' ') || s.Contains('\t') || s.Contains('\n') || s.Contains('\r')) return "";

        int schemeAt = s.IndexOf("://", StringComparison.Ordinal);
        if (schemeAt > 0)
        {
            string head = s.Substring(0, schemeAt).ToLowerInvariant();
            return head is "http" or "https" or "file" ? s : "";
        }

        // //example.com/x 这种协议相对写法：补 https
        if (s.StartsWith("//", StringComparison.Ordinal)) return "https:" + s;

        // "mailto:a@b.com" / "javascript:..." / "about:blank" 这类是别的协议，不是网址：
        // 不补 https（补出来就是一条不存在的域名，比不认更糟）
        if (LooksLikeForeignScheme(s)) return "";

        // 裸域名 / 裸路径：有「.」就补 https
        if (s.Contains('.')) return "https://" + s;

        return "";
    }

    /// <summary>
    /// 冒号前面全是字母（mailto / javascript / about 这种），也就是"这行字其实是一个别的协议的 URI"。
    /// 冒号前带点或带数字的不算（example.com:8080 是"域名 + 端口"，那是网址）。
    /// </summary>
    private static bool LooksLikeForeignScheme(string s)
    {
        int colon = s.IndexOf(':');
        if (colon <= 0 || colon > 12) return false;

        for (int i = 0; i < colon; i++)
        {
            char c = s[i];
            if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z'))) return false;
        }

        return true;
    }

    /// <summary>是不是一个能交给 WebView2 的绝对网址（file:// 也算）。</summary>
    public static bool IsNavigable(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;

        string s = url.Trim();
        if (!s.Contains("://", StringComparison.Ordinal)) return false;

        return Uri.TryCreate(s, UriKind.Absolute, out var uri)
               && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps
                   || uri.Scheme == Uri.UriSchemeFile);
    }
}
