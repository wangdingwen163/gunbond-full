# ASSETS_CREDITS — 素材来源与授权清单

> **用途**：上架审核的保命文件。任何素材被问"你凭什么能用"，这里必须能立刻答出来。
> **同步去向**：Steam 内容调查的「生成式 AI 内容披露」项，必须与本文一致。
> **建立**：2026-09-27（P0 审计）｜ **维护**：每引入新素材就加一行
> **规则**：`玩家会看到的一切（游戏内 + 商店页）必须是自制、已购授权或明确可商用`；AI 只用于脑暴/概念参考/文档。

---

## 一、🔴 高风险项（已实测定位，必须先处理）

| # | 素材 | 路径 | 被谁引用 | 风险 | 处置 | 状态 |
|---|---|---|---|---|---|---|
| R1 | **AI 生成的准星图** | `Assets\ChatGPT Image 2025年12月9日 14_14_44.png` | **`CrosshairUI.prefab`** + `Materials\ChatGPT Image ....mat` | Steam 需披露 AI 生成内容 | ✅ **自绘十字线替换**（它只是个准星，10 分钟） | ☐ 待做 |
| R2 | **Zombunny（教程僵尸兔）** | `Assets\Zombunny.prefab` | **`Scenes\SampleScene.unity`** | Unity 官方教程素材，**商售随包分发有风险** | 换自制 / 已购授权素材（很可能是「兔」敌人） | ☐ 待做 |
| R3 | 来源不明图 | `Assets\77646b44-3c27-47a1-ac19-d8c154736b02.png` (2.1 MB) | `Materials\77646b44-....mat` | 来源不明 | 查该材质是否用在场景里；不用就删 | ☐ 待查 |
| R4 | Survival Shooter 教程整包 | `Assets\_CompletedAssets\` | ✅ 实测**主场景 0 引用** | 教程资产不宜随商售分发 | P1-03 删（分批 + 验证编译） | ☐ 待做 |
| R5 | TMP 示例 | `Assets\TextMesh Pro\Examples & Extras\` | 示例场景自引用 | 同上 | P1-02 删（**TMP 本体保留，本体可商用**） | ☐ 待做 |
| R6 | Castle 爆炸特效包 | `Assets\Explosion Effect\Castle Pack\` | 其自带 Demo 场景 | 授权未知 | 查 Asset Store 授权条目（可否商用 / 需否署名） | ☐ 待查 |
| R7 | 教程 PDF | `Assets\Tutorials-SurvivalShooter-Upgrade to 5.pdf` | ✅ 零引用 | 无 | 直接删 | ☐ 待做 |
| R8 | 中文字体 | `Assets\Fonts\` | 全 UI | 商用授权未知 | **换成 SIL OFL 字体**（思源黑体 / Noto Sans SC，可商用免署名） | ☐ 待做 |
| R13 | 敌人受击/死亡粒子材质 | `Assets\_Imported\Art\Materials\FluffParticleMaterial.mat` + `Art\Textures\PuffSprite.png` | **7 个敌人 prefab**（3× `HitParticles` / 4× `DeathParticles`） | `.meta` 时间戳 **2016-02-24**、贴图名 `PuffSprite` —— 高度疑似 Unity 官方示例包，商售有风险 | **2026-11-15：换自制贴图（程序化生成）+ 整链迁入 `_Project\`** | ✅ **已关闭** |

---

## 二、分类清单（逐项填，填完才能上架）

### 2.1 美术 — 角色 / 敌人

| 素材 | 路径 | 来源 | 授权 | 需署名 | AI 生成 | 处置 |
| `PuffSprite.png` | `Assets\_Project\Art\Textures\` | **自制**（2026-11-15 程序化生成：7 瓣不规则云团 + 径向明暗，128×128） | 自有 | ❌ 不需要 | ❌ 否 | 替换原外部图（原图已移入 `.bak_1115_assets/removed`） |
| `FluffParticleMaterial.mat` | `Assets\_Project\Art\Materials\` | **自制配置**（内置 Standard shader + `_ALPHABLEND_ON`，引用自制 PuffSprite） | 自有 | ❌ 不需要 | ❌ 否 | 2026-11-15 由 `_Imported` 迁入（GUID `01ffe1f3…` 不变，7 个 prefab 引用完好） |
|---|---|---|---|---|---|---|
| | | | | | | |

### 2.2 美术 — 场景 / 道具 / UI

| 素材 | 路径 | 来源 | 授权 | 需署名 | AI 生成 | 处置 |
|---|---|---|---|---|---|---|
| | | | | | | |

### 2.3 音效 / 音乐

| 素材 | 路径 | 来源 | 授权 | 需署名 | AI 生成 | 处置 |
|---|---|---|---|---|---|---|
| `SoundEffects.mixer` | `Assets\_Project\Audio\Mixers\` | Unity Audio Mixer 配置（空分组，无第三方内容） | 自有配置 | ❌ 不需要 | ❌ 否 | 2026-11-15 由 `_Imported` 迁入，**GUID 不变**（5 个敌人 prefab 引用完好） |
| 枪械开火 `SFX_Fire_{AR,SG,SR,GL}` | `Assets\_Project\Audio\SFX\Weapons\` | **自制程序化合成**（numpy） | 自有 | ❌ 不需要 | ❌ 否 | 响度统一 **−23.1 dBFS** |
| 火焰枪 `SFX_Fire_FT` | 同上 | 自制（持续 loop 音） | 自有 | ❌ 不需要 | ❌ 否 | 刻意压低 **−26.9 dBFS** |
| 敌人受击/死亡音 | `Assets\_Project\Audio\SFX\Combat\` | **自制程序化合成**（骨骼咔哒 / 塌散） | 自有 | ❌ 不需要 | ❌ 否 | 每事件 3 变体 |
| | | | | | | |


#### 2.3b 音频响度标准（2026-11-13 实测拉平 · 2026-11-15 定稿）

| 类别 | 目标 | 实测 | 判据 |
|---|---|---|---|
| 枪械开火（AR/SG/SR/GL） | **−23.1 dBFS** | 4 把全部 −23.1（极差 ≤0.03 dB） | 50ms 短时 RMS 峰值 → dBFS |
| 火焰枪（FT，持续 loop） | **−26.9 dBFS** | 刻意比单发低 3.8 dB | 持续音同响度会压住 BGM |
| 同一事件的多变体 | 极差 **0.00 dB** | 12 个开火变体一致 | `SoundLibrary.clipGains[]` 逐 clip 增益 |

> 改法：`Editor/P2_5_AudioBalance.cs` 测 50ms 短时 RMS → 按类别目标算增益（clamp −15..+6 dB）→ 写回 `SoundLibrary.asset` 的 `clipGains[]`。

### 2.4 字体

| 字体 | 路径 | 来源 | 授权 | 需署名 | 备注 |
|---|---|---|---|---|---|
| | `Assets\Fonts\` | | | | 系统字体**不能**随包分发 |

### 2.5 代码 / 插件

| 名称 | 来源 | 授权 | 备注 |
|---|---|---|---|
| TextMeshPro | Unity 官方包 | Unity 附带 | 本体可商用 |
| URP / Burst / Timeline | Unity 官方包 | Unity 附带 | 可商用 |
| `_CompletedAssets` 教程脚本 | Unity 官方教程 | 学习用途 | **不从 build 分发** |

---

## 三、AI 使用记录（决定 Steam 披露怎么填）

| 用途 | 是否随游戏交付给玩家 | 是否需在 Steam 披露 |
|---|---|---|
| 文档 / 策划 / 数值表 | ❌ 否 | ❌ 不需要 |
| 代码助手 / 重构建议 | ❌ 否 | ❌ 不需要 |
| **准星图（R1）** | ✅ **是**（在 `CrosshairUI.prefab` 里） | ⚠️ **需要** —— 除非按 R1 替换掉 |
| 概念参考图（不上线） | ❌ 否 | ❌ 不需要 |

> **结论**：**只要 R1 完成替换，Steam 内容调查的「生成式 AI 内容」即可整项勾「无」。**
> Steam 政策要点（已核实）：只披露「随游戏交付、玩家会消费到的 AI 生成内容」；**开发过程中使用 AI 工具不需要披露**。

---

## 四、变更记录

| 日期 | 变更 |
|---|---|
| 2026-09-27 | 建立；用 GUID 反查定位 R1（AI 图 → 准星）、R2（Zombunny → 主场景引用） |
| 2026-11-15 | **R13 关闭**：`FluffParticleMaterial` + `PuffSprite` 由外部素材换为**自制**（程序化生成 7 瓣云团），整链迁入 `_Project\Art\`；`SoundEffects.mixer` 迁入 `_Project\Audio\Mixers\`（GUID 不变，5 个 prefab 引用完好）；新增 **2.3b 音频响度标准**（−23.1 dBFS / FT −26.9） |

---

<!-- project: path:C:\Users\liyaj\.openclaw\workspace\study-agent -->
