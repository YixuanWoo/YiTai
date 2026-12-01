# 月度体检 · 2026-12（对应 MAINTENANCE-PLAN §1.3）

- 任务编号：T-CYCLE-8a03914a
- 执行席位：执行（doubao）｜上级：工程执行（engineering）
- 执行时间：2026-12-01 10:01–10:20（本地时间，Asia/Shanghai）
- 体检对象：`D:\开源\YiTai`（仓库根所在目录；本报告为唯一新增文件）
- 本月是否季度月：**否**（季度月为 1/4/7/10 月；2026-12 不在其中）→ 第 1.4 节「每季依赖与安全复查」**本轮不适用**，第 6 步未执行（原因见 §6）

## 本轮不可交付项

| 项 | 状态 | 原因 | 建议 |
|---|---|---|---|
| 根目录 `YiTai.exe` 与 `dist\YiTai.exe` 同步 | **未同步，需人工确认** | 根目录那份正被屋主的实例占用（PID 23948，2026-11-30 19:27:58 启动，路径 `D:\开源\YiTai\YiTai.exe`），`build.ps1` 按设计只给警告、不让发布失败 | 屋主关掉译台后执行 `Copy-Item D:\开源\YiTai\dist\YiTai.exe D:\开源\YiTai\YiTai.exe -Force`，再复核两份 sha256 一致 |
| 月度报告落入 `docs\reports\` 并入库 | 已落盘，未入库 | 本卡边界：不执行 `git add/commit/push` | 由归口人按需提交 |

## 结论速览

| 步骤 | 结论 | 关键数字 |
|---|---|---|
| 1 Release 演练 | 构建与产物通过；根目录同步 **未同步，需人工确认** | `dist\YiTai.exe` 62,170,169 字节 / 10:02:56；根 `YiTai.exe` 62,170,170 字节 / 11-22 16:49:48 |
| 2 数据安全复查 | **通过**（三项各有结论） | 真实 `settings.json` 11-30 18:45:19 早于本月首次跑测 12-01 10:01:49；跑测后未变 |
| 3 TODO 过期项清理 | 大体成立；**6 条勾选项缺「验证命令+结果」**，2 处数字口径过时 | 待办见 §3 表（逐条给条目号） |
| 4 大文件抽样压测（T-17） | 数据已留档；**发现两个新增风险**（行号在 50 万字时量不到、持续输入后进入 100% CPU 忙态） | 输入 8.8–9.6 ms/字；内存 299–366 MB；行号微基准 2,664–3,332 ms/次但应用内只量到 1 行 |
| 5 风险登记表核对 | 9 条中 8 条仍成立，**1 条过时（T-17 那行）** | 待办见 §5 表 |
| 6 每季复查 | **不适用**（非季度月） | — |

---

## 1. Release 演练

**命令**

```powershell
& pwsh -NoProfile -File "D:\开源\YiTai\build.ps1" -Release
```

（按 `MAINTENANCE-PLAN` §4.2：Debug 构建 → 冒烟测试 → `dotnet publish` 自包含单文件 → 复制到仓库根）

**输出摘要**

- 编译：`0 个警告` / `0 个错误`
- 冒烟测试：`全部通过 ✓（417 项）`（`MAINTENANCE-PLAN` 与项目规范写的 176 项是 2026-11-16 基线；现基线 417，只增不减，未删测试）
- 发布：`完成：D:\开源\YiTai\dist\YiTai.exe（59.3 MB）`
- 复制根目录：`根目录那份正在运行，没能覆盖：The process cannot access the file 'D:\开源\YiTai\YiTai.exe' because it is being used by another process.`
- 退出码 `0`，耗时 29.6 s
- 全量日志：`C:\Users\wuhao\AppData\Local\Temp\yitai-monthly-202612\gate-release.log`

**两份产物实测（字节 + 修改时间）**

| 文件 | 字节 | 修改时间 | MB |
|---|---|---|---|
| `dist\YiTai.exe` | 62,170,169 | 2026-12-01 10:02:56.043 | 59.29 |
| 根 `YiTai.exe` | 62,170,170 | 2026-11-22 16:49:48.997 | 59.29 |

两份不一致（差 1 字节、修改时间差 9 天），原因是根目录那份**仍是 2026-11-22 的构建产物**，本轮没能覆盖。

**判定：未同步，需人工确认（不算发布成功）。**

- 失败定位：不是脚本或产物问题，是文件占用。占用进程：`YiTai`，PID 23948，启动于 2026-11-30 19:27:58，路径正是仓库根 `YiTai.exe`（屋主的日常实例，窗口标题「译台 — 小王子」）。
- 建议：按项目规范「删除/替换一律可恢复、不动用户正在编辑的会话」，**不要杀进程**；屋主关闭后手工一条 `Copy-Item` 即可，然后复核两份 sha256 与字节数一致。
- `dist\YiTai.exe` 本身通过：59.29 MB，处于「60MB 量级」口径内，修改时间晚于本轮所有源码文件。

---

## 2. 数据安全复查

### 2.1 测试仍落 `%TEMP%` 沙箱、`YITAI_CONFIG_DIR` 重定向仍在用

**命令**

```powershell
Select-String -LiteralPath "D:\开源\YiTai\tests\YiTai.Tests\Program.cs" -Pattern 'NewSandbox|YITAI_CONFIG_DIR|yitai-tests-'
```

**输出摘要（文件:行）**

- `tests\YiTai.Tests\Program.cs:43-48` —— `string NewSandbox()`：`Path.Combine(Path.GetTempPath(), "yitai-tests-" + Guid.NewGuid()...)`，第 45 行建目录。
- `tests\YiTai.Tests\Program.cs:67` —— 第一处调用 `string box = NewSandbox();`
- `tests\YiTai.Tests\Program.cs:71` —— `Environment.SetEnvironmentVariable("YITAI_CONFIG_DIR", Path.Combine(box, "config"));`（全仓 `YITAI_CONFIG_DIR` 仅此 1 处；测试是单进程顺序执行，环境变量进程级生效，后续 `NewSandbox()`（849 行的 `wbox`、1492 行的 `annBox`）沿用同一重定向）
- `tests\YiTai.Tests\Program.cs:849`、`:1492` —— 另两个沙箱调用点

**判定：通过。**

### 2.2 真实 `%APPDATA%\YiTai\settings.json` 修改时间早于本月首次跑测

| 时间点 | 值 | 来源 |
|---|---|---|
| 真实 settings.json 修改时间 | 2026-11-30 18:45:19.532（2,421 字节） | `(Get-Item "$env:APPDATA\YiTai\settings.json").LastWriteTime`，跑测前记录 |
| 本月首次跑测时间 | 2026-12-01 10:01:49.833 起（`build.ps1 -Release`） | 本轮开工时刻 |
| 跑测结束后再查 | 2026-11-30 18:45:19.532（未变） | 10:20 复查 |

**判定：通过** —— 跑测没有覆盖真实设置；T-17 压测全程用 `YITAI_CONFIG_DIR=%TEMP%\yitai-t17\cfg` 重定向，真实设置文件三次复查时间戳一致。

### 2.3 `backups\` 备份链完整、备份名保留原扩展名

**命令**

```powershell
Get-ChildItem -LiteralPath "D:\Benny\20_项目\小王子翻译\08-译台工程\backups" | Sort-Object LastWriteTime
```

（只读列举真实项目备份目录，未写入）

**输出摘要**

- 共 28 个备份文件，时间跨度 2026-11-12 → 2026-11-30，无空洞日（最近一段：`第19章-工作台-20261128.md` 74 字节 → `第19章-工作台-20261129.md` 243 字节 → `第21章-工作台-20261130.md` 3,123 字节）
- 命名实例：`第21章-工作台-20261130.md`（`{stem}-工作台-{stamp}{原扩展名}`，扩展名 `.md` 保留）
- 扩展名保留的**双扩展名验证**由冒烟断言覆盖，本轮门禁实跑通过：`✓ 同名不同扩展名各备份一份`、`✓ 备份保留原扩展名`（对应 `tests\YiTai.Tests\Program.cs:149-165`，`.md` 与 `.txt` 各备一份）

**判定：通过。**

---

## 3. TODO 过期项清理（`docs\TODO.md`）

**命令**

```powershell
Select-String -LiteralPath "D:\开源\YiTai\docs\TODO.md" -Pattern '\[x\]|\[ \]|T-1[3-8]'
# 再按条目块检查是否含「验证 / 命令 / 结果」痕迹
```

**输出摘要**

- 勾选项 33 条、未勾选项 4 条（T-15 / T-16 / T-17 / T-18）。
- 未勾项现状正确：T-15（签名）、T-16（检查更新）、T-17（性能实测）、T-18（英文界面）均仍是 `[ ]`，没有把没做的功能写成承诺；T-14 条目的「远端挂 Release 仍未做」边界仍写在本条末尾。
- 受阻项 T-13（缺 `workflow` scope）已在 2026-11-17 解除并勾掉，现状描述（run 44001556402 绿、`-warnaserror`、`N ≥ 202`）与仓库现状一致，但**数字口径已过时**（现 417 项）。

**判定：合格但需补账，逐条待办如下（本轮只读，不改文件）：**

| 条目号 | 问题 | 建议动作 |
|---|---|---|
| T-23 | 「*完成*」只写"新增两条断言"，无验证命令与结果 | 补一行：`.\build.ps1` 0 警告 0 错误、417 项全过（断言「同名不同扩展名各备份一份」「备份保留原扩展名」），数据取本轮 2026-12-01 实跑 |
| T-24 | 同上，只有"新增断言"描述 | 补 `.\build.ps1` + 417 项 + 断言名「新建后 LastTranslationId 在清单里真实存在」 |
| T-25 | 同上 | 补 `.\build.ps1` + 417 项 + 断言名「null 集合 / null Id 不炸」 |
| T-26 | 同上（且连带改了旧断言） | 补 `.\build.ps1` + 417 项 + 3 条 CJK 拼接断言名 |
| T-2 | 有「*验收* / *完成*」但没有命令输出 | 补一行命令与结果（`src`+`tests` 计数 0、0 警告 0 错误、417 项全过） |
| T-10 | 有验收描述，无命令与结果 | 补一行命令与结果（同上） |
| T-13 | 条目内基线写 `N ≥ 202`，现基线 417 | 只改 TODO 里的数字到 417；`.github\workflows\ci.yml` 不动（项目规范禁止改 workflow，且 417 ≥ 202 仍然过） |
| T-17 | 本轮已产出抽样数据，条目仍是 `[ ]` 空描述 | 在本条补一句"2026-12 抽样数据见 `docs\reports\monthly-2026-12.md` §4"，结论保持未完成（未做增量改造） |
| T-21 | 「已完成，等真机实测」——仍处待实测 | 保持现状即可；本轮未做进度高亮真机回归（不在 §1.3 范围） |

---

## 4. 大文件抽样压测（T-17）

**沙箱与证据路径（全部在 `%TEMP%`，未落真实项目目录）**

- 沙箱根：`C:\Users\wuhao\AppData\Local\Temp\yitai-t17`
- 项目副本：`...\yitai-t17\proj`（复制自 `samples\demo`）
- 压测文档：`...\yitai-t17\proj\translations\大文档-50万字.md` —— **500,000 字 / 1,500,000 字节 / 每 50 字一行 ≈ 10,001 逻辑行**（Markdown 软换行口径下应用显示「1 段」）
- 配置重定向：`...\yitai-t17\cfg\settings.json`（`LastProjectRoot` 指向沙箱项目；`YITAI_CONFIG_DIR` 指向该目录）
- 输入探针：`...\yitai-t17\probe.ps1`（UI Automation + `WM_CHAR` 直接投递，绕开输入法；未改应用源码）
- 行号微基准：`...\yitai-t17\lnprobe`（一次性 WPF 探针，复刻 `RebuildEditorLineNumbers` 的逐行 `GetRectFromCharacterIndex` 循环，控件参数照 `Theme.xaml`：Microsoft YaHei / 15 / LineHeight 29 / Padding 18,8,14,18 / Wrap / 宽 633）
- 截图：`...\yitai-t17\shot-500k.png`

**命令（摘要）**

```powershell
$env:YITAI_CONFIG_DIR = "$env:TEMP\yitai-t17\cfg"
Start-Process "D:\开源\YiTai\dist\YiTai.exe"
pwsh -NoProfile -File "$env:TEMP\yitai-t17\probe.ps1" -ProcessId <pid> -Action burst -Count 50 -Key q
pwsh -NoProfile -File "$env:TEMP\yitai-t17\probe.ps1" -ProcessId <pid> -Action mem
dotnet run -c Release --project "$env:TEMP\yitai-t17\lnprobe" -- "<沙箱文档>" 3
```

**三个数字**

| 指标 | 实测值 | 说明 |
|---|---|---|
| 连续输入延迟 | **20 字连打 192.2 ms（9.6 ms/字）**；**50 字连打 440.7 ms（8.8 ms/字）**；单字端到端 14.0–17.4 ms | 从投递字符到界面接住（字数计数刷新）的墙钟时间；含 WPF 重排。稳态下跟得住人手 |
| 行号重建耗时 | 微基准：**10,001 行逐行测位 = 2,664 / 2,751 / 3,332 ms 每次重建**；应用内实测：**只量到 1 行** | 微基准在整篇排版未充分缓存时属上限值；应用里 `GetRectFromCharacterIndex` 对视口外的行返回空矩形（`Height ≤ 2`），所以重建实际几乎没做事 |
| 内存占用 | 加载后 **WorkingSet 299.3–318.1 MB**（私有 218.1–220.7 MB）；输入数百字后 **334–366 MB**（峰值 366 MB） | `Get-Process` 读数，同一进程多时点采样 |

**两个新发现（本轮只记录，不改造）**

1. **50 万字时行号栏失真**：截图 `shot-500k.png` 里译文行号只有顶部一个「1」，其余 10,000 行没有号码——与「应用内只量到 1 行」互相印证：`GetRectFromCharacterIndex` 对超长 TextBox 视口外行返回空矩形，`RebuildEditorLineNumbers` 把它们全算作 `missed`，重试 3 次后以「只有 1 行有位置」收尾。旧风险登记写的「行号只标逻辑行」只解释了折行不编号，没覆盖这一条。
2. **持续输入后进入 100% CPU 忙态**：两轮自建实例都复现——第一轮先 20/50 字各一轮正常（8.8–9.6 ms/字），随后连投 100/200/200 字后进入忙态；第二轮按人类节奏（250 ms/字）打 20 字后即进入忙态。忙态特征：CPU 持续满一核（实测 45.2 s/45 s、20.4 s/20 s）、`diag.log` 心跳在 `00:10` 后停写、自动保存停摆（磁盘连续 ≥3 分钟无更新）、UI Automation 调用超时（`FindAll` 0x80131505）。两次都在 3 分钟以上未自愈，最后手工结束自建实例（屋主的 23948 未动）。触发阈值不稳定，**根因未定位**。

**判定：数据留档完成 → 通过；但结论是"不能投增量改造"之外还要单独立项。**

- 建议：新开一张 T-17a（诊断类，不改代码）：①行号在大文档下按「可见区 + 缓冲」测位，视口外不测；②输入链路对「重建行号 / 全篇排版」做防抖与节流；③先把忙态的调用栈抓出来（`procdump` 或 `dotnet-stack`），再决定改哪里。本轮按红线不动源码。
- 本轮压测数据不改变「无真实卡顿反馈不投入改造」的既有取舍，但把「已知边界」从"未实测"变成了"有实测且发现两处问题"。

---

## 5. 风险登记表核对（`docs\MAINTENANCE.md` 第 6 节，共 9 条）

| # | 条目 | 本轮核对结果 | 依据 |
|---|---|---|---|
| 1 | CI 红灯（T-13 已绿） | 仍成立（本地口径）；远端 run 状态**本轮未核**（不做 git 操作、未联网查 Actions） | 本地门禁 0 警告 0 错误、417 项全过 |
| 2 | 根目录 exe 与 dist 不同步 | 仍成立，且本轮再次命中 | 见 §1：占用导致只警告 |
| 3 | 测试 15/16 找不到源码 | 仍成立（脚本已兜住） | `build.ps1:18` `Set-Location -LiteralPath $root` 在位 |
| 4 | 行号只标逻辑行 | 仍成立（设计取舍），但**需补一条**：50 万字时只量到 1 行 | 见 §4 发现 1 |
| 5 | `==高亮==` 编辑区无色 | 仍成立 | 本轮未改相关代码，门禁含对应断言全过 |
| 6 | PDF 不抽文字层 | 仍成立 | 同上（方案 A 未变） |
| 7 | 进度键 `rel:` / `abs:` | 仍成立 | `src\YiTai.Core\Project\ProgressStore.cs:42-43`（`RelPrefix`/`AbsPrefix`） |
| 8 | 大文件卡顿（T-17） | **过时**：已从"未实测"变为"已实测，有两处问题" | 见 §4 |
| 9 | settings.json 可能被手改坏 | 仍成立 | `src\YiTai.Core\AppSettings.cs:85` 起兜 null 集合，门禁含 `null 集合不炸` 断言全过 |

**判定：过时项 1 条（第 8 行），逐条待办：**

| 条目 | 待办动作 |
|---|---|
| §6 第 8 行（大文件卡顿 T-17） | 改写为：实测 50 万字/10,001 行，输入 8.8–9.6 ms/字、内存 299–366 MB；**行号只量到 1 行**、持续输入后进入 100% CPU 忙态（根因未定）；数据见 `docs\reports\monthly-2026-12.md` §4；处置见新条目 T-17a |
| §6 第 4 行（行号只标逻辑行） | 追加半句：超长文档（≥50 万字）下视口外行量不到位置，行号栏只有首行号码 |
| §6 第 1 行（CI 红灯） | 下次有人推代码时顺手核一次 Actions 最新 run 的 conclusion，再把"已绿"的事实刷新到当前日期 |

---

## 6. 每季依赖与安全复查（§1.4）—— 本月不适用

2026-12 **不是**季度月（1/4/7/10 才是），按任务说明跳过第 6 步：

- 未做依赖审计、未做 `WebView2` 安全更新核对、未做工具链一致性核对、未做凭据扫描、未做回滚演练。
- 上述四项留待 2027-01 的月度体检一并执行。

（顺带记录、不作为第 6 步结论：本轮开工时 `dotnet --version` 输出 `10.0.401`，在 10.0.x 线内。）

---

## 自证

1. **未打 tag、未 push、未 `gh release create`**：本轮全程只执行 `build.ps1 -Release`（其内部只有 build / 冒烟 / publish / 复制根 exe），没有调用 `git`、`gh`，也没有执行任何发布命令。
2. **未执行 `git add` / `git commit` / `git push`**：本轮没有对仓库做任何 git 操作（含 `git status`）；`D:\开源\YiTai` 内除本节所述报告文件外，没有新增或修改任何被 git 跟踪的内容。构建产物 `bin/`、`obj/`、`dist/`、根 `YiTai.exe` 均为 `.gitignore` 覆盖的产物。
3. **未改动源码 / 脚本 / 工程文件 / `project.json` / `.yitai`**：`src\`、`tests\`、`tools\`、`build.ps1`、`*.csproj`、`.github\`、`docs\TODO.md`、`docs\MAINTENANCE.md`、`docs\MAINTENANCE-PLAN.md` 全部未动（§3、§5 的修改建议只写在本报告里，交给下一张卡执行）。
4. **未新增依赖**：`YiTai.App` 仍只有 `Microsoft.Web.WebView2 1.0.4314.35`，`YiTai.Core` 仍零 `PackageReference`。
5. **未写任何凭据**：本报告只出现仓库路径、`%TEMP%` 沙箱路径、真实设置文件的时间戳与字节数；不含账号、令牌、密码、译稿正文。真实项目备份目录只做只读列举。
6. **数据未落真实项目目录**：T-17 的 50 万字文档、配置、探针、截图全部在 `%TEMP%\yitai-t17` 下；真实 `D:\Benny\20_项目\小王子翻译\08-译台工程` 只被读取目录清单（无写入），真实 `%APPDATA%\YiTai\settings.json` 时间戳三次复查未变。
7. **未杀用户进程**：本轮共起过 4 个沙箱实例（PID 28896 中途自行退出、21448 / 16652 / 30120 由本轮手工结束），全部是 `YITAI_CONFIG_DIR` 指向 `%TEMP%\yitai-t17\cfg` 的自建实例；屋主的 PID 23948 全程未动。
