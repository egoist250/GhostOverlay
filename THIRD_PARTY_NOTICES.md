# 第三方来源、权利与分发提示（THIRD_PARTY_NOTICES）

> 适用版本：GhostOverlay **V1.2.3**（2026-12-31）。
> 本文件用于说明本项目引用/使用的第三方游戏内容、地图底图、资料与攻略来源，以及对外分发前的授权注意事项。**本文件不构成法律意见，也不授予任何第三方内容的许可。** 项目自身许可状态见 [`LICENSE`](LICENSE)。

## 1. 总则

1. **项目许可**：GhostOverlay 的原创代码、文档与界面采用 **MIT + No Capture License（MITNC-1.1）**：对非 Excluded Party 授予 MIT 式使用、复制、修改、发布、分发、再许可与销售权利；对实施不对称研究限制或 VIP 门控的 AI 实验室及其关联方保留权利（`NC` = No Capture，不是 NonCommercial）。该协议属于 source-available，非 OSI 开源许可；详见 [`LICENSE`](LICENSE) 与上游 [the-shop/mitnc](https://github.com/the-shop/mitnc)。
2. **第三方内容归原权利方**：本仓库与发布包中引用的游戏名称、游戏内容、地图/地点派生示意图、维基与攻略文字、视频链接与截图等，其著作权、商标权及其他权利归各自权利人所有；本项目不主张对上述第三方内容的所有权。
3. **仅作资料索引/引用**：来源 URL、标题、作者/平台名称用于署名与追溯；离线数据库中的资料为人工整理/翻译/摘要，不保证与官方最新版本一致；游戏版本双基线见 [`README.md`](README.md) 与 [`docs/DATA_SCHEMA.md`](docs/DATA_SCHEMA.md)。
4. **对外分发前必须确认授权**：在公开发布、再分发、商业使用或打包分发前，请逐项确认游戏内容、底图、维基/攻略/视频内容及商标使用的再分发、署名、相同方式共享或其他适用条款；如无法确认，应先移除/替换相关资源或取得许可。
5. **权利方通知**：如权利方认为本仓库/发布包中的某项内容侵犯其权利，请通过项目维护渠道联系；维护者应在核实后移除或替换相关内容。

## 2. 游戏与商标

| 权利方 / 内容 | 说明 |
| --- | --- |
| **Kinetic Games** — 《Phasmophobia（恐鬼症）》 | 游戏名称、游戏内容、商标与相关素材版权归 Kinetic Games 所有。本项目是第三方、非官方的离线资料查询工具，**未获 Kinetic Games 批准、认可或背书**，也不宣称官方合作。游戏版本事实（数据库/Atlas 目标 0.21.0.1；地图笔记 `checkedThrough=0.21.1.0`）引用自官方公告/补丁说明与社区资料，官方链接见 `src/GhostOverlay/Data/sources.json` 与 `src/GhostOverlay/Data/database-version.json`。 |

## 3. 资料、攻略、视频与图片引用

以下来源在 `src/GhostOverlay/Data/sources.json`（V1.2.3 共 **151 条**登记）与 `src/GhostOverlay/Assets/Atlas/field-notes.json`（22 条笔记、27 个来源 URL 引用）中被引用；具体条目、标题、URL、访问日期与用途以 `src/GhostOverlay/Data/sources.json` 为准：

| 来源 / 权利方 | 域名（示例） | 本项目中的用途 | 引用规模（口径） |
| --- | --- | --- | --- |
| **Wattle Wiki** | `phasmophobia.wattle.wiki` | 地图/鬼魂/钥匙（Key、Car 等）资料与地图笔记来源 | 笔记来源 **8** 条 URL 引用（4 条车钥匙各引用 Key+Car）；另有多条地图/点位/鬼魂来源登记 |
| **Phasmopedia** | 见 `src/GhostOverlay/Data/sources.json` 中 `phasmopedia_*` 记录 | 地图/鬼魂资料与来源页面 | V1.2.3 补登记 5 个地图页（6 Tanglewood Drive、42 Edgefield Road、13 Willow Street、Grafton Farmhouse、Bleasdale Farmhouse）及其他已登记条目 |
| **dotesports** | `dotesports.com` | 枫林木屋钥匙、希望角灯塔钥匙攻略 | 笔记来源 **2** 条 URL 引用（另含其他攻略来源登记） |
| **YouTube** | `youtube.com` | 42 号地下室钥匙视频证据 | 笔记来源 **1** 条 URL 引用 |
| **抖音（Douyin）** | `douyin.com` / `www.douyin.com` | **15 条 A–D 待验证地图隐藏点**社区视频线索（集数 2–7，共 6 个视频） | 笔记来源 **15** 条 URL 引用；全部 `status=待验证`、`checkedThrough=0.21.1.0`、`gameVerified=false` |
| **destructoid** | `destructoid.com` | 42 号地下室门锁攻略、希望角灯塔藏点攻略 | 笔记来源 **1** 条 URL 引用（另含藏点攻略来源登记） |
| **kgznmsl** | `kgznmsl.icu`（`maps.html` 与 `img/*`） | 地图资料/底图来源图片引用 | V1.2.3 补登记 12 个图片 URL 及 `maps.html`；`atlas.json` 的 `layoutReference`/`versionSource` 指向该站 |
| **其他登记来源** | 见 `src/GhostOverlay/Data/sources.json` | 官方公告、Wikia/社区/攻略/背景资料等（含 Steam 社区、Reddit 等历史来源） | 以 `src/GhostOverlay/Data/sources.json` 全部 **151 条**为准；部分为背景/未被实体直接引用，不等同于全部被运行数据使用 |

- 对上述来源的引用不表示其作者/平台认可本项目；资料文字经整理/翻译/摘要，可能存在延迟或误差（历史版本或社区猜测已明确标注 `status=待验证`、`gameVerified=false`）。
- 抖音/YouTube 等视频内容仅登记链接与集数/时间点线索，不随包分发视频文件；其作者/平台权利归原作者与平台所有。

## 4. 地图底图、图集与界面素材

| 资源 | 位置（仓库） | 说明 |
| --- | --- | --- |
| 地图示意图底图（50 张 PNG） | `src/GhostOverlay/Assets/Atlas/base/**/*.png` | 随发布包分发（`src/GhostOverlay/Assets/Atlas/base/`）。为《Phasmophobia》地点/楼层派生的中文示意图或参考图片（来源/制作参考 `atlas.json` 的 `versionSource`、`layoutReference`、`merge` 与 `src/GhostOverlay/Data/sources.json`，包括 kgznmsl 等第三方来源）。**其权利归原权利人/原作者；对外分发前须确认授权。** |
| 图集元数据 | `src/GhostOverlay/Assets/Atlas/atlas.json` | 本项目整理的图层/坐标/分区/图例/哈希数据；引用 `layoutReference=https://kgznmsl.icu/maps.html`；坐标全部为 `schematic` 示意图。 |
| 地图笔记 | `src/GhostOverlay/Assets/Atlas/field-notes.json` | 22 条社区线索/钥匙提示（来源见 §3）；编译嵌入 `GhostOverlay.dll`，不松散分发。 |
| 纸面纹理 | `Assets/Casebook/paper.png` | 界面纸面背景纹理（Resource 编译嵌入）。如涉及第三方素材，权利归原权利人；来源/授权状态以仓库历史为准，分发前确认。 |
| 图标 | `Assets/GhostOverlay.ico` | 程序/托盘图标（资源嵌入）。 |
| 界面样式/代码 | `src/GhostOverlay/Integration/Casebook.xaml`、`Themes/PaperScrollBars.xaml`、`Views/` 等 | 项目原创代码/界面资源（MITNC-1.1，Source-Available；非 Excluded Party 可商用）。 |

- 本项目**不随包分发**游戏本体、游戏安装文件、视频、网页快照或第三方完整文章；发布包仅含运行所需 exe/DLL/.NET 运行时、`Data/`、`src/GhostOverlay/Assets/Atlas/atlas.json`、`src/GhostOverlay/Assets/Atlas/base/` 50 PNG 与 `PRIVACY.txt`（详见 `scripts/publish.ps1` 与 `release-manifest.json`）。

## 5. 对外分发检查清单

- [ ] 确认 Kinetic Games 对《Phasmophobia》名称/内容使用/商标引用的要求（非官方声明、不得暗示背书）。
- [ ] 确认 50 张底图与 `paper.png` 的来源与再分发许可（如无明确授权，替换为自制/已授权素材）。
- [ ] 确认 Wattle Wiki、Phasmopedia、dotesports、YouTube、抖音、destructoid、kgznmsl 等资料/攻略/视频引用符合其条款与署名要求；必要时仅保留链接并移除大段转载内容。
- [ ] 确认 `src/GhostOverlay/Data/sources.json`（151 条）与 `field-notes.json` 中的来源/署名准确；不删除 `THIRD_PARTY_NOTICES.md`/`LICENSE`/`PRIVACY.txt` 的权利声明。
- [ ] 对外分发前由权利人/法务确认；本文件不构成法律意见。

## 6. 变更记录

- 2026-12-31（V1.2.3）：首次补充 `LICENSE`、`THIRD_PARTY_NOTICES.md` 与随包 `PRIVACY.txt`；来源登记由 122 补至 151 条；15 条 A–D 待验证笔记来源为抖音视频（见 `docs/地图核对.md` 与 `field-notes.json`）。
