# GUNBOND

俯视角射击 × 枪械融合 Roguelite。一个人从系统、数值、关卡做到 UI、音效接入与打包发布。

- **在线试玩页**：https://wangdingwen163.github.io/gunbond-trial/
- **试玩包**：v0.2gh29 · Windows 64 位 · 免安装 · 中英双语
- **设计复盘（两篇）**：
  - 上篇《一把武器怎么变成一套系统》 https://zhuanlan.zhihu.com/p/2090591371254031828
  - 下篇《同一把尺子量自己：我给 GUNBOND 打了 7 分，四十分钟后把它推翻了》 https://zhuanlan.zhihu.com/p/2112699046343209279

## 技术栈

| | |
|---|---|
| 引擎 | Unity **2022.3.62f3c1** |
| 渲染 | URP 14.0.12（含后处理） |
| 语言 | C# |
| UI | uGUI + TextMeshPro（中英双语切换） |
| 输入 | Unity Input System（键鼠 / 手柄） |
| 数据 | ScriptableObject 驱动：武器 / 融合 / 波次 / 成就均可在 Inspector 调 |

## 仓库结构

```
Assets/_Project/
  Scripts/            154 个 C# 脚本
    Core/             50   局内循环、关卡调度、存档、暂停与时间缩放
    UI/               86   封面 / HUD / 升级三选一 / 图鉴 / 军械库 / 成就 / 结算 / 致谢
    Enemies/          40   敌人行为与首领
    FX/               30   命中、爆炸、状态特效
    Player/ Weapons/ Pickups/ Data/ Util/ Audio/ Editor/
  Data/               41 个 ScriptableObject（含 35 把武器配置）
  Art/ Textures/ Materials/ Prefabs/
  Scenes/Gunbond_Main.unity    唯一场景，其余全部运行时生成

Packages/ ProjectSettings/     标准 Unity 工程配置
ASSETS_CREDITS.md              第三方资源逐条来源
THIRD_PARTY_LICENSES.md        许可证原文摘录
EULA.md  PRIVACY.md            试玩包随附条款
```


## 界面

<table>
<tr>
<td width="50%"><img src="docs/shots/ui_fusion.jpg" alt="融合面板"><br><sub><b>融合面板</b>　5 把基础枪 × 6 种材料 = 30 条配方；每条只在数据层改，不动战斗逻辑</sub></td>
<td width="50%"><img src="docs/shots/ui_codex.jpg" alt="图鉴"><br><sub><b>图鉴</b>　融合 / 敌人 / 材料 / 战绩 / 成就 五页，收集进度与弱点一并给出</sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/shots/ui_armory.jpg" alt="军械库"><br><sub><b>军械库</b>　7 节点永久强化，价格与缺口同屏显示（残响不足时给「还差 N」）</sub></td>
<td width="50%"><img src="docs/shots/ui_levelup.jpg" alt="升级三选一"><br><sub><b>升级三选一</b>　局内成长主入口，选项池按当前构筑加权</sub></td>
</tr>
</table>

## 打开方式

1. 装 Unity **2022.3.62f3c1**（同系列 2022.3.x 一般也能开，会提示升级）
2. Unity Hub → Add project from disk → 选本目录
3. 首次打开会导入资源（含 LFS 资源，仓库已启用 Git LFS，需先 `git lfs install`）
4. 打开 `Assets/_Project/Scenes/Gunbond_Main.unity`，Play

> 打包脚本：`打包.ps1`（本机路径相关，按需改）

## 玩什么

- **枪械融合**：5 把基础枪 × 6 种材料 → 30 条融合配方，每条改的是手感而不是数字
- **单局循环**：5 层 × 3 波 + 首领 → 局内升级三选一 → 死亡结算（层数 / 击杀 / 用时 / 残响）
- **成长曲线**：军械库 7 节点永久强化，测试前提是「不点永久强化也能过第 3 层」
- **图鉴与成就**：30 个条目 + 20 条成就

## 关于第三方资源

美术、音频大量使用 CC0 / 开放许可资源（KayKit、Kenney、Noto Sans SC 等），逐条来源见
[`ASSETS_CREDITS.md`](ASSETS_CREDITS.md)，许可证原文见 [`THIRD_PARTY_LICENSES.md`](THIRD_PARTY_LICENSES.md)。
本仓库公开仅用于作品展示；如需用于其他用途，请以各资源的原始许可证为准。

## 许可

**代码**采用 MIT 许可，见 [LICENSE](LICENSE) —— 可自由阅读、引用、二次开发，保留版权声明即可。
**美术与音频资产不适用 MIT**：它们多数来自 KayKit / Kenney 等 CC0 资源包，少量为作者自制，
逐条来源见 [ASSETS_CREDITS.md](ASSETS_CREDITS.md)，许可证原文见 [THIRD_PARTY_LICENSES.md](THIRD_PARTY_LICENSES.md)。

---

王鼎文 · 大连理工大学 软件工程 · 2029 届
