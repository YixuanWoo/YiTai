// ============================================================
// RefDocSpec.cs —— 对照栏里的"这一栏放什么"
// ============================================================
//
// 一栏就是"一个文件"，没有别的分类。
// ★ 早期版本这里有个 RefKind（跟随当前章 / 项目里的源文件 / 项目里的译文 / 项目外文本），
//   四个值里三个早就不再生效、默认值还指向死语义 —— 已经整块删掉了。
//   旧项目里的 .yitai\panes.json 还带着 "Kind" 字段，读的时候由 JsonSerializer
//   直接忽略（不认识的键默认跳过），所以老项目打开照样能摆回来。
//
// 它**不写进 project.json**。project.json 说的是"这本书怎么翻"；
// 栏怎么摆、摆几栏，是"这个软件上次什么样"，属于 .yitai\panes.json（settings.json 里另存一份兜底）。
//
// Path 约定：项目内的文件尽量存相对项目根的路径（换台机器、整个文件夹拷走也还在），
//            项目外的存绝对路径。
//            Mode="browser" 的那一栏，Path 存的是网址（空 = 内置首页），不按文件路径折。
//
// ★ 为什么新字段叫 Mode 而不是 Kind（这里踩过坑，别改回去）：
//   旧 .yitai\panes.json 里本来就写着 "Kind": 3（当年那个 RefKind 的数字）。
//   若新字段叫 Kind 且是 string，反序列化「数字→字符串」会抛 JsonException，
//   被 PaneLayoutStore.Load 的 catch 吞掉 → 返回空布局 → 用户升级后所有栏位、
//   所有文件记忆一起消失，而且不报错。旧文件里不存在的键名才是安全的键名。
// ============================================================

namespace YiTai.Core;

public sealed class RefDocSpec
{
    public string Path { get; set; } = "";

    /// <summary>给人看的备注，程序不解释。</summary>
    public string Label { get; set; } = "";

    /// <summary>
    /// 这一栏是什么形态：空串 = 文件栏（资料 / PDF 原件）；"browser" = 浏览器栏。
    /// 旧文件没有这个键 → 读出来是空串 → 就是文件栏，行为与升级前一致。
    /// </summary>
    public string Mode { get; set; } = "";

    /// <summary>
    /// 这一栏的显示比例，1 = 100%。只影响这一栏怎么画，不碰文件本身。
    /// 放在这里是为了跟栏位一起被记住：同一份资料，你上次放大到 150% 看，下次还是 150%。
    /// </summary>
    public double Zoom { get; set; } = 1.0;
}
