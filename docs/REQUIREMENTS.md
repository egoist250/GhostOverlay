# GhostOverlay V1.2.3 需求与验收基线（纯手动查询版）

> 记录日期：2026-12-31。本文件为 **V1.2.3（审计修复后）** 的当前需求基线，覆盖此前 V1.1.1 / V1.2.0 / V1.2.2 中与现行冲突的内容。
> 目标游戏：Phasmophobia（数据库/Atlas 目标版本 **v0.21.0.1**；地图笔记 `checkedThrough` **0.21.1.0**，双基线见下）；平台：Windows 10/11 x64；技术栈：C# / .NET 10 / WPF；版本：**1.2.3**。

## 零、V1.2.3 审计修复验收要求

本节为 V1.2.3 新增/强制的验收口径。自动化证据与未实机项统一记录在 [`TEST_RESULTS_V1.2.3.md`](TEST_RESULTS_V1.2.3.md)；未实机项不得以自动化代替。

### 0.1 安全（SEC）

| 编号 | 要求 | 最低验收证据 |
| --- | --- | --- |
| SEC-01 | 畸形/缺字段/类型异常的 Atlas 加载不得崩溃、不得让主程序退出；必须记录完整警告并降级/回退到内置或上一份有效数据，界面/诊断可继续使用 | 自动化：畸形 Atlas 目录/JSON 用例不抛未处理异常并产生降级警告；正常 Atlas 回归通过 |
| SEC-02 | 异常日志必须完整记录异常类型、消息、堆栈与内部异常（仅进程内存，有长度上限、不落盘）；诊断窗口展示完整异常信息 | 自动化：日志条目字段与截断/内部异常用例；诊断窗口代码复核；实机诊断界面为未实机项 |
| SEC-03 | 路径安全必须拒绝重解析点（junction/symlink 等）与越界路径，防止便携配置/数据路径逃逸程序允许范围 | 自动化：junction/重解析点拒绝用例；`PathSafety` 回归 |
| SEC-04 | 便携配置写入必须使用临时文件 + 安全替换；拒绝硬链接/重解析点等危险目标；失败只警告并回退内存生效，不写注册表/AppData/系统目录 | 自动化：硬链接/安全替换用例；便携配置保存/取消/失败路径回归 |
| SEC-07 | 设置校验必须做空值防御（如空 `Shortcuts` 集合、null 字段），不得因 null 崩溃 | 自动化：设置校验空值用例；设置窗口/便携配置回归 |

### 0.2 正确性（F-01…F-05）

| 编号 | 要求 | 最低验收证据 |
| --- | --- | --- |
| F-01 | 无游戏运行时，经托盘显式恢复/显示的面板必须保持显示，不得被前台许可轮询立即隐藏；游戏退出后也应尊重手动打开意图 | 自动化：无游戏/游戏退出后恢复显示用例；真实托盘为未实机项 |
| F-02 | 设置/选图对话框打开期间按 Alt+Tab 切换外部应用：前台许可判定必须正确，不得误把外部应用当允许前台、不得抢回外部前台焦点；切回游戏/本应用后按原状态恢复 | 自动化：对话框期间 Alt+Tab 状态用例；真实跨进程 Alt+Tab 为未实机项 |
| F-03 | 游戏最小化（含到托盘/任务栏）但本应用交互面板仍在前台时，必须保留该面板，不因“游戏最小化”误隐藏 | 自动化：游戏最小化 + 本应用前台用例；真实桌面行为为未实机项 |
| F-04 | 游戏最小化到托盘过程不得出现面板闪现；隐藏/显示切换不得重复写样式或触发 `SWP_FRAMECHANGED` 闪屏 | 自动化：最小化/恢复压力与样式幂等用例；真实托盘为未实机项 |
| F-05 | `--ghost-query` 独立模式的设置入口/窗口闭包必须成立：不依赖主覆盖层控制器与游戏窗口即可打开设置、关闭后不异常退出，独立模式可正常退出 | 自动化：`--ghost-query` 设置闭包/退出用例；发布包内独立模式 GUI 启动为未实机项 |

### 0.3 数据（DATA-F1…F4）

| 编号 | 要求 | 最低验收证据 |
| --- | --- | --- |
| DATA-F1 | `src/GhostOverlay/Data/sources.json` 登记所有被引用来源（补登记缺失 URL 至 **151 条**；含 5 个 Phasmopedia 地图页、12 个 kgznmsl 图片 URL、2 个 Wattle Key/Car、4 个攻略/视频、6 个抖音视频），统一 URL 归一化规则 | 数据脚本/测试核对 151 条、被引用 URL 归一化后均有登记；`database-version`/文档计数一致 |
| DATA-F2 | 文档与校验口径区分“**50 个图层路径**”与“**45 个唯一内容**”，明确列出 5 对普通/受限字节级复用（`point_hope` F2/F3、`prison` F1、`brownstone_high_school` F1、`sunny_meadows_mental_institution` F1）；不得宣称“50 张唯一底图/4 张受限版全部独立” | 文档/校验文案复核；PNG SHA-256 实测 50 文件 45 唯一、逐层哈希匹配 |
| DATA-F3 | 鬼魂资料正文统一使用卡片新名（雷兽、达彦）；`nameZh`（雷魂、达魇）与 `aliases` 保留旧称用于日志顺序/检索/兼容，不再新旧混用造成同一卡片口径冲突 | 数据/渲染复核（`ghosts.json` 与资料卡/预览输出）；检索旧称仍命中 |
| DATA-F4 | 拟魂提示必须基于证据候选集合，不得被搜索词过滤误判为“证据已排除/不在候选”；搜索词只影响列表显示；提示与实际证据逻辑自洽 | 自动化：orb 确认/排除 3^7 组合 + 搜索词交互用例；文本与候选集合一致 |

### 0.4 构建/测试/发布治理（V-01 等）

| 编号 | 要求 | 最低验收证据 |
| --- | --- | --- |
| V-01 | 归档/审计/旧发布/工具脚本/文档/CI 目录必须排除出默认编译与发布项（`archive/`、`audit/`、`release/`、`tools/`、`scripts/`、`.github/`、`docs/`）；不得被当作源码编译或打进 ZIP | `src/GhostOverlay/GhostOverlay.csproj` 的 `DefaultItemExcludes` 复核；干净构建/发布产物清单 |
| 测试运行器 | 明确不是 `dotnet test`；自定义控制台运行器在 `GHOSTOVERLAY_ONLY` 过滤时必须提示“过滤模式（非全量结果）；跳过 N 项”；验证/发布门禁拒绝过滤模式，必须“失败 0 项、跳过 0 项” | `scripts/verify.ps1` 拒绝该环境变量并校验统计行；最终结果见 `TEST_RESULTS_V1.2.3.md` |
| PDB 去除 | 发布参数 `-p:DebugType=none`；发布目录/ZIP 不含 `.pdb`；本地 `dotnet build` 的 `DebugType` 不作为发布依据 | `scripts/publish.ps1` 参数与禁止扩展名校验；发布清单复核 |
| 发布治理 | `publish.bat` 转发到 `scripts/publish.ps1`；版本单一来源为 csproj `<Version>`；默认先跑 `scripts/verify.ps1`；统一输出 `release/GhostOverlay/`、`release/GhostOverlay-v1.2.3-win-x64.zip`、`release/SHA256SUMS`、`release/release-manifest.json`、`release/README.md`；正斜杠 ZIP 条目、顶层 `GhostOverlay/`、包含 `PRIVACY.txt`；暂存后原子替换、可重复运行；`-SkipTests` 仅本地调试并在清单标记 | 2026-12-31 实测：`publish.bat` 全流程通过，327 文件，ZIP SHA-256 `D12B25D6…C9D4`，清单/校验和一致 |
| CI | `.github/workflows/ci.yml` 在 Windows 上安装 .NET SDK 10.0.405 并运行 `scripts/verify.ps1`（Debug/Release 构建 + 全量冒烟） | 配置已落盘；远端运行结果为未实机项（首次 push 后观察） |

## 一、项目定位与安全边界

1. 独立、离线、免安装的纯手动游戏资料查询工具，只做两件事：手动选择/切换地图后查看公开固定可能点位与地图笔记；手动打开鬼魂查询，对 7 项证据做三态标记并查看中文速查资料。
2. 默认静默：首次启动不显示任何面板；玩家通过 F6/F7、托盘菜单或独立模式主动打开。
3. 零游戏侵入：不读取/修改游戏内存、不注入 DLL、不挂钩游戏进程、不模拟输入、不修改游戏文件、不采集屏幕/截图、不做 OCR/图像模板/日志同步/键鼠推断、不联网、不上传、不包含遥测/统计/广告/自动更新/崩溃上报；不宣称官方批准、未获 Kinetic Games 批准或背书、不宣称零封号。“零侵入”指上述禁用清单，不排斥标准 Win32 窗口 API 的前台识别/焦点归还/解除系统光标裁剪（`ShowWindow`/`SetForegroundWindow`/`AttachThreadInput`/`ClipCursor(NULL)`）；游戏窗口按进程名 `Phasmophobia` 匹配，不校验路径/签名（本地同名进程信任假设，SEC-05/06）。
4. 不使用管理员权限、不安装驱动/服务/启动项，不写注册表、AppData 或系统目录。
5. 仅当用户在设置中勾选“记住设置”并保存时，才在 EXE 旁写便携配置 `portable-settings.json`；写入失败用警告提示并回退内存生效（SEC-03/SEC-04）。默认仅本次运行内存有效；取消勾选并保存尽力删除旧配置。
6. 单实例运行；托盘提供设置、暂停/恢复、地图查询、鬼魂查询、结束调查、退出；彻底退出后无残留进程/后台任务。日志仅内存保存（SEC-02）。
7. 随发布包分发 `PRIVACY.txt`；第三方内容/底图/游戏内容权利归原权利方（`THIRD_PARTY_NOTICES.md`），项目采用 MIT + No Capture License（MITNC-1.1，Source-Available，非 OSI 开源；`LICENSE`）；对外分发前确认授权。

## 二、地图数据与 Atlas 资源

1. 运行时以 `src/GhostOverlay/Assets/Atlas/atlas.json`（`schema=GhostOverlay.Atlas/2`，`targetGameVersion=0.21.0.1`）与 `src/GhostOverlay/Assets/Atlas/base/` 50 个 PNG 路径（45 个唯一内容，5 对复用）为唯一底图与点位来源；`src/GhostOverlay/Data/maps.json` 主楼层 `spawnPoints` 为空。
2. 保留 `src/GhostOverlay/Data/ghosts.json`（30 只鬼魂及 `cardZh` 中文速查卡）、`evidence.json`（7 种）、`cursed_items.json`（7 种）；按主键 `id` 维护 `src/GhostOverlay/Data/maps.json`、`cursed-possessions.json`、`sources.json`、`database-version.json`。
3. 数据计数必须一致：30 鬼魂（26 已核对 + 4 部分核实）、7 证据、17 地图（13 普通 + 4 受限）、50 图层（46 主方案 + 4 备用布局）、19 套布局每套恰好 7 件、119 主点位 + 14 备用 = 133、22 条地图笔记（7 `钥` + 15 条 A–D 待验证）、**151 条来源记录**、数据库版本 1.1.0。
4. **双版本基线**：数据库与 Atlas 目标版本 **0.21.0.1**（`verifiedAt`/`compiledOn` 2026-12-17/18）；地图笔记 15 条 A–D 的 `checkedThrough=0.21.1.0`、`status=待验证`，仅表示社区线索核验参考版本，不代表官方确认或数据库整体升到 0.21.1.0；界面/文档/发布说明不得混淆。
5. 不按英文名重新生成地图主键：餐厅 `nell_diner`（Atlas `nells_diner`）、受限精神病院 `sunny_meadows_restricted`（Atlas `sunny_meadows_mental_institution_restricted`）显式映射并严格区分普通/受限版。
6. `atlas-adjusted.json`：先核对地图 key 集合、图层路径/SHA-256、图例/图钉映射、实际 PNG 哈希；通过才采用，否则忽略并回退 `atlas.json` 记录警告；畸形 Atlas 按 SEC-01 安全降级不崩溃。
7. 所有 119+14 点位均为 `accuracy=schematic`、`gameVerified=false` 的示意图坐标；不得标为实测；不得推断本局随机生成物品。
8. 界面只显示简体中文地图名、楼层、房间/位置短句与编号图例；禁止把英文别名、内部 ID、楼层代码拼到界面上。

## 三、地图窗口（F6 / F10）与学校规则

1. 纸面“调查手册”外观（暗黄旧纸只铺一次、暗红圈号/细墨线、宋体标题、左下“攻略示意，未实机复核”）；地图默认鼠标穿透、不抢焦点；F7、F10 或设置对话框打开时取消穿透。
2. 定位采用 `PanelDock` + 两个独立可空 `Anchor`：1920×1080@50% 两框各 390×362 物理像素，地图 `(37,359)`、鬼魂 `(1493,359)`；只有真实拖动（超过系统阈值并完成捕获）才写回对应侧 Anchor；整框限制在游戏客户区；双击拖动柄只复位该侧；设置“恢复默认位置”清空两侧 Anchor（不清调查状态）；普通点击/Show/Hide/Loaded/Tick/切层/筛选/缩放/改窗口尺寸均不写位置；客户区/DPI/缩放变化时按新范围重排不累加。
3. 顶部提供中文地图选择与搜索选图入口；入口方案与楼层分开选择；F8 只在当前方案内切换楼层（未选入口方案的受限高中不切层）；**切层必须复位地图内部缩放/平移**（同层开关不重置），点击图例跨层跳转保留对应高亮；切层不得写 Anchor。
4. 褐石高中普通版默认显示正门门厅放大层（明确显示“正门”）；受限版首次选图后先显示“正门开放 / 左侧楼梯 / 右侧楼梯”，未选前不绘制任何点位/图例为空；选定后：正门开放一楼 7 件；左侧楼梯一楼 6 件 + 二楼召唤阵 1 件；右侧楼梯一楼 6 件 + 二楼召唤阵 1 件；任何时刻只汇总/显示当前方案 7 件。
5. 底图等比完整显示并居中留白；图钉锚点严格按“实际图片内容矩形左上角 + 归一化坐标 × 显示宽高”计算；留白、缩放、拖动、DPI 换算正确且不重复乘 DPI；圆号绘于 `displayX/displayY`（缺失回退 `x/y`），偏移时从真实落点画引线与小实心点。
6. 地图内部滚轮缩放（100%–400%）、左键拖动平移、`+/-`、复位；不联动窗口尺寸；状态写回本局 `MapRoundState`。右侧图例按 `pin` 升序，圆号/图例双向联动高亮并展示 `roomZh` + `detail`；点击图例自动切层并突出图钉。
7. **地图笔记（22 条）**：按 `image` 相对路径 + 底图 `sha256` 匹配图层；`钥` 显示“【钥】”，A–D 显示“【A·待验证】”等；位于当前方案当前楼层图例最前；不计入 7 件诅咒物品计数；24 步环形避让 + 引线，不覆盖圆号；未选入口方案的受限高中不显示笔记；切层/缩放/拖动后按新视口重算。
8. 图钉/圆号避让不改真实锚点；无 `samples/` 预置预览图，预览图由测试运行时生成/重定向输出。

## 四、鬼魂查询窗口（F7）

1. 纸面“调查手册”外观；默认靠右垂直居中（PanelDock/Anchor）；标题栏提供 F7 提示、排除所选、结束调查、设置齿轮、关闭按钮；与地图窗口独立并存。
2. 顶部 7 项标准证据三态循环 `○ 未处理 → ✓ 确认 → ✕ 排除`；点击循环，符号与颜色区分。
3. 显示候选数量（候选 n/30）、搜索、仅看候选、重置筛选；默认日志三列顺序展示 30 只（仅中文名），未命中置灰；搜索支持中文名/旧称/隐藏英文别名（界面只显示中文）。
4. 选中鬼魂显示中文速查短卡：优先核心特征 → 验证方法 → 猎杀条件（猎杀理智/速度/熏香防猎）→ 待查证据（带当前 ✓/○/✕ 标记）；名称行整行可点展开完整中文资料（面板内滚动、固定“↑ 收起详情”）；切换鬼魂重建内容并回顶、无旧资料残留。
5. 外观/界面只显示简体中文名；中文旧称/别名（雷魂、达魇等）可检索；鬼魂正文统一使用卡片新名（雷兽、达彦），旧称仅作检索/兼容（DATA-F3）。
6. 三态证据筛选：`Confirmed` 要求鬼魂可能产生该证据；`Excluded` 要求鬼魂不可能产生；`Unknown` 不约束；可能证据集合 = `Evidence + SpecialEvidence + AdditionalEvidence + NightmareForcedEvidence` 映射到 7 种证据 ID；拟魂额外灵球计入可能证据（确认灵球保留拟魂、排除灵球排除拟魂）；拟魂提示基于证据候选集合，不受搜索词误判（DATA-F4）。
7. 支持 `--ghost-query` 独立模式，不依赖游戏/地图并可正常退出；设置入口/窗口闭包满足 F-05。

## 五、快捷键、焦点、窗口与状态管理

1. 默认快捷键：F6 开/关地图；F7 开/关鬼魂查询；F8 当前方案内切层；F9 暂停/恢复；F10 选图状态；Ctrl+F12 结束调查；设置中可自定义并检测重复/游戏常用键冲突（SEC-07 空值防御）。
2. 观察式读取：仅轮询 `GetAsyncKeyState` 并检测按下沿，不注册全局热键、不拦截/模拟输入；长按不连跳。
3. 前台许可：仅游戏前台或本应用地图/鬼魂交互窗口（含搜索框、设置/选图对话框）前台时响应快捷键与保持显示；切到其他软件/Alt+Tab 只隐藏不关闭、切回恢复此前可见面板；F-02 对话框期间 Alt+Tab 前台许可正确；F-01 无游戏托盘恢复显示不被误隐藏；F-03 游戏最小化但本应用前台时保留面板；F-04 最小化托盘不闪现。
4. `OverlayController.Tick` 必须明确处理地图/鬼魂窗口/设置或选图对话框/焦点状态，避免锁死或焦点残留；关闭/隐藏/暂停后释放交互焦点回游戏（若本应用持有焦点）；独占全屏激活失败仅记录提示，不强行解锁系统鼠标。
5. 本局状态由 `QuerySession` 持有：F7 开关/关闭按钮、切换地图、失焦、暂停、改缩放、关闭重建窗口均不得清空证据标记、手动排除、候选、搜索、仅看候选、已选鬼魂或地图方案/楼层/缩放/选中图钉/详情展开/滚动；跨层切换复位地图缩放/平移。
6. 只有明确“重置筛选”、结束调查（按钮/Ctrl+F12/托盘）或退出程序才清空相应内容：重置筛选清空证据标记/手动排除/搜索/仅看候选但保留当前查看鬼魂；结束调查/退出清空全部本局状态；游戏退出/窗口消失也清空本局状态（F-01 的显式托盘恢复除外）。
7. F9 暂停只允许 F9/托盘恢复；暂停保留状态与开关意图，恢复后还原此前可见状态（仍受前台许可约束）。
8. 双窗口并存：F6/F7 各自开/关；关闭一个不影响另一个；关闭时若 F10/设置仍在操作则等待最后一个交互界面关闭；F7 延迟激活前必须重新校验前台许可（Alt+Tab 后不抢焦点）。
9. 托盘菜单项与状态栏文案使用当前自定义快捷键（按住模式/静默/暂停），不写死默认键。

## 六、界面风格、设置与适配

1. **纸面 Casebook 主题（现行）**：`Assets/Casebook/paper.png` + `Integration/Casebook.xaml`（及 `Themes/PaperScrollBars.xaml`），暗黄旧纸只铺一次、暗红圈号/细墨线、宋体标题、清晰正文、纸面细滚动条；外框由 `PanelDock` 390×362 设计视图经 `Viewbox` 适配物理框。
2. **已废弃**：V1.1.1 的“紧凑暗色仪器风格”（主背景 `#090F12`、薄荷绿 `#78F5AA`、暗色面板等）已被 V1.2.0 纸面主题取代，不再作为 V1.2.3 验收要求；历史记录见 `CHANGELOG.md`。
3. 界面大小：40%–120%，步进 5%，默认 50%（1920×1080 基准两框 390×362；可用空间钳制）；设置窗口提供大小/联动/独立微调、快捷键、显示模式、便携“记住设置”开关与“恢复默认位置”；对话框居中并收进工作区；取消恢复、保存提交。
4. 支持游戏所在显示器工作区（跨屏/负坐标正确）与 100%/150%/200% DPI：按物理像素与 DPI 换算布局，不依赖主屏或写死分辨率；支持 1080p、1440p、4K、超宽屏与窄屏滚动。
5. 设置/选图对话框不改变面板调查状态/Anchor；便携配置写入遵守 SEC-03/SEC-04，失败回退内存并警告。

## 七、测试、发布与验收

1. 构建环境：Windows x64；`.NET SDK 10.0.405`（`global.json` 固定且 `scripts/verify.ps1` 校验 `dotnet --version` 完全一致）；无 NuGet 包依赖。
2. 测试不是 `dotnet test`：使用自定义控制台运行器：

```powershell
dotnet run --project tests/GhostOverlay.SmokeTests/GhostOverlay.SmokeTests.csproj -c Debug
dotnet run --project tests/GhostOverlay.SmokeTests/GhostOverlay.SmokeTests.csproj -c Release
```

或一键 `scripts/verify.ps1`（Debug/Release 构建 + 全量冒烟，要求失败 0、跳过 0）。过滤模式（`GHOSTOVERLAY_ONLY`）仅本地调试并明确提示，不得作为全量验收；验证/发布门禁拒绝过滤模式。
3. 测试必须覆盖（当前注册 23 项：20 项既有回归 + 3 项审计回归）：正式数据库/Atlas 2（17 图/50 层/19 套×7/119+14/50 PNG 哈希/45 唯一内容/5 对复用/22 条笔记/151 来源断言）、atlas-adjusted 与畸形降级、三态证据与拟魂提示（含搜索交互）、会话状态与切层复位、焦点策略（F-01…F-04 自动化；F-05 静态复核/独立模式 GUI 未实机）、地图/鬼魂/设置/选图窗口、PanelDock/Anchor/DPI、窗口复用与稳定性、Alt+Tab 状态、延迟激活、交互压力、纸面面板、预览输出；安全回归（SEC-01/02/03/04/07 等）。
4. 发布：`publish.bat` 转发 `scripts/publish.ps1`；默认先跑 `scripts/verify.ps1`；`dotnet publish src/GhostOverlay/GhostOverlay.csproj -c Release -r win-x64 --self-contained true`，`PublishSingleFile=false`、`PublishTrimmed=false`、`DebugType=none`、固定 `PathMap`；ZIP 正斜杠条目、顶层 `GhostOverlay/`、包含 `PRIVACY.txt`；产物位于 `release/`：`GhostOverlay/`、`GhostOverlay-v1.2.3-win-x64.zip`、`SHA256SUMS`、`release-manifest.json`、`README.md`；不得包含源码、测试、`.pdb`、脚本、文档、`tests/`、`samples/`、`Backups/`、`archive/`、`audit/`、便携配置/`portable-settings.json`。
5. 验收记录：每次发布前必须运行测试并把环境、命令、Debug/Release 通过/失败/跳过数、审计修复验证项、发布包大小/哈希/文件数、**未实机清单**写入 [`TEST_RESULTS_V1.2.3.md`](TEST_RESULTS_V1.2.3.md)（当前已回填 2026-12-31 实测：Debug/Release 23/23、ZIP 75,849,991 字节/SHA-256 `D12B25D6…C9D4`/327 文件）。不得用编译成功或自动化通过冒充实机通过。
6. **未实机清单（必须明示）**：真实 Phasmophobia 独占全屏；真实跨进程 Alt+Tab；真实系统托盘（菜单/状态/最小化恢复/不闪现）；多屏/混合 DPI/负坐标；ZIP 解压后 GUI 启动；15 条 A–D 待验证笔记（0.21.1.0 热修后有效性/遮挡/可读性）与 7 条钥；F-01…F-05 的真实桌面交互；示意图坐标与真实游戏位置一致性。
7. 交付物（当前仓库实际）：`README.md`、`CHANGELOG.md`（含 V1.2.2 及更早历史）、`docs/REQUIREMENTS.md`、`docs/TEST_RESULTS_V1.2.3.md`、`docs/先读我.md`、`docs/地图核对.md`（自动生成）、`docs/DEVELOPMENT.md`、`docs/DATA_SCHEMA.md`、`docs/ATLAS_INTEGRATION.md`、`src/GhostOverlay/Assets/Atlas/README.md`、`THIRD_PARTY_NOTICES.md`、`LICENSE`、`PRIVACY.txt`、`docs/changes.diff`（重新生成并通过 `git apply --check`）、`tools/generate_map_notes_doc.py`、`tools/generate_changes_diff.py`、`release/` 发布产物、`AGENTS.md` 与 `docs/agents/`。历史报告（`docs/history/BUGFIX_REPORT_V1.2.2.md`、`docs/history/TEST_RESULTS_V1.2.2.md`、`docs/history/CHANGES_V1.2.2.diff`）仅适用于 V1.2.2；不再要求不存在的 `VERIFICATION.md`/`TESTING.md`/预览图/`Backups/`。
8. 维护约束：不修改全局配置、不安装系统依赖；文档中的旧 26 条笔记、暗色仪器风、`Backups/`、不存在报告链接不再作为验收依据；改动 `field-notes.json` 后必须重跑 `tools/generate_map_notes_doc.py` 并同步测试断言/数据文档。

## 八、历史需求与废弃项（明确不再验收）

- 旧 26 条地图笔记（7 `钥` + 13 `躲` + 2 `藏` + 4 `险`，含“柳树街画布”“楼梯下方/穿地”等）：**已废弃**，当前为 22 条（7 `钥` + 15 条 A–D 待验证）。
- V1.1.1 “紧凑暗色仪器风格”/`#090F12`/`#78F5AA`/暗色滚动条/旧暗色地图选择器：已被 V1.2.0 纸面 Casebook 主题取代。
- 旧 `Release\GhostOverlay` 目录/拒绝覆盖的 `publish.bat`/根目录 ZIP 输出、`Release-1.2.3\` 目录：已废弃，统一为 `release/` 原子发布。
- 旧 `V1.2.0_ACCEPTANCE_REPORT.md`、`OPTIMIZATION_REPORT_V1.2.1.md`、`PERFORMANCE_V1.2.1.md`、`VERIFICATION.md`、`TESTING.md`、`F7_FIX_REPORT.md`、`Backups/`、仓库内固定 `samples/` 预览图：不存在或不再作为当前交付物；`samples/` 仅由测试运行时生成/可重定向。
- 旧 `docs/changes.diff`（26 条旧数据、文件头损坏、`git apply --check` 失败）：废弃，不得使用；以 `tools/generate_changes_diff.py` 从 `archive/GhostOverlay-v1.2.2` 重新生成的补丁为准。
