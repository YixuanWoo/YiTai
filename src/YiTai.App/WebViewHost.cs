// ============================================================
// WebViewHost.cs —— 全进程共用一个 WebView2 环境
// ============================================================
//
// 为什么必须共用（而不是每个控件各建一个）：
//   WebView2 的"环境"绑的是一个用户数据目录。同一个目录下多个控件各建各的环境，
//   会在真机上打架 —— 多栏同开时白屏 / 初始化失败（invalid state），
//   而且每个环境各拉一套 msedgewebview2.exe，进程成倍涨。
//
// 所以：PDF 栏与浏览器栏都走 EnsureCoreWebView2Async(共用的 env)，
//       用户数据目录仍是老地方 %LOCALAPPDATA%\YiTai\WebView2（升级不换缓存目录、不丢 cookie）。
//
// 两条硬约束（都有具体报错样子的，别改回去）：
//   1. 控件进了可视树（Loaded 之后）才许调 EnsureCoreWebView2Async —— 否则 not in visual tree；
//   2. 环境建好之前绝不碰 web.Source —— 先设 Source 会触发**隐式**初始化（用默认环境），
//      和共用环境冲突 → 白屏（PDF 栏上一次就是这么白掉的）。
//
// 退路：本机实测共用环境不稳时才改成浏览器栏独立目录（%LOCALAPPDATA%\YiTai\WebView2-Browser），
//       代价是多一套缓存目录、多一份内存，PDF 栏行为不许退。
// ============================================================

using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace YiTai.App;

internal static class WebViewHost
{
    private static readonly object Gate = new();
    private static Task<CoreWebView2Environment>? _env;

    /// <summary>WebView2 的用户数据目录（缓存、cookie 都在这儿）。与升级前完全一致。</summary>
    public static string UserDataFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YiTai", "WebView2");

    /// <summary>整进程唯一的那个环境。建失败（缺运行时等）时下次调用会重试，不把失败结果缓存一辈子。</summary>
    public static Task<CoreWebView2Environment> EnvironmentAsync()
    {
        lock (Gate)
        {
            if (_env == null || _env.IsFaulted || _env.IsCanceled)
                _env = CoreWebView2Environment.CreateAsync(
                    browserExecutableFolder: null,
                    userDataFolder: UserDataFolder,
                    options: null);

            return _env;
        }
    }

    /// <summary>
    /// 浏览器栏的默认页：不联网也能看见、也能截图取证的内置首页。
    /// 只用内联样式，不引任何外部资源（离线不会转圈）。
    /// </summary>
    public const string HomeHtml =
        "<!DOCTYPE html><html lang=\"zh-CN\"><head><meta charset=\"utf-8\">" +
        "<title>浏览器栏</title></head>" +
        "<body style=\"margin:0;font-family:'Microsoft YaHei',sans-serif;background:#ffffff;color:#1f2933\">" +
        "<div style=\"padding:30px 28px\">" +
        "<div style=\"font-size:15px;font-weight:600\">在这一栏输入网址，回车打开</div>" +
        "<div style=\"margin-top:12px;font-size:12.5px;line-height:1.9;color:#52606d\">" +
        "<div>· 只接网址，不做搜索：像 <b>https://example.com</b> 这样写。</div>" +
        "<div>· 裸域名也行：<b>example.com</b> 会自动补成 https://example.com。</div>" +
        "<div>· 认不出来时会提示「输入完整网址，例如 https://example.com」。</div>" +
        "<div>· 这一栏只看不写：不改你的文件、不进项目清单，关法与别的对照栏一样（栏头 ✕）。</div>" +
        "</div></div></body></html>";
}
