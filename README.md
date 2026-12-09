# 怪奇旅伴 · 工程原型（Project: Bizarre Brigade）

> 基于 **Unity `2022.3.62f2c1`** 打造的 2D 俯视角肉鸽波次生存小游戏，参考《绝区零》内置街机《怪奇旅伴》。  
> 工程设计兼顾 **可玩闭环**、**游戏测开（SDET）全链路可测试性** 与 **技术美术（TA）表现规格**。

---

## 一、 操作指南

| 按键 | 功能说明 |
| :--- | :--- |
| **`WASD` / 方向键** | 8 方向移动（战斗中会自动索敌发射） |
| **`J`** | **战斗**：Q 弹顶击，将身旁旅伴高速敲飞触发各自旋转过载技，并震退贴脸敌人<br>**商店**：与木箱、刷新台、传送门交互购买/刷新/进下一波 |
| **`E`** | 商店交互备用键 |
| **`K`** | 随时暂停并打开 **属性 / 旅伴 / 遗物** 三页签详情面板 |
| **`M`** | 一键开启/静音复古街机音效 |
| **`F1` / `` ` ``** | 展开/收起 **QA 调试控制台**（加金币/钻石、刷宝箱、必出黑市、250 怪压测、跳波次） |

---

## 二、 核心玩法与系统特色

1. **三大差异化主角流派**：
   - **阿工（均衡型）**：开局自带 1 只眯眼狐，自由构筑。
   - **袋袋（挂机吸金流）**：战斗阶段移速锁定为 `0`（禁止按 `J` 蠕动偷移），全图 `999` 吸金，初始生命/护甲/回血更高；进商店恢复 `5.5` 移速防止软锁死。
   - **卡牌国王（共享流）**：主角关闭自动射击，旅伴上限 `+2`，初始高伤害与高暴击赋能全队。
2. **10 名旅伴 & 6 大羁绊进度可视化**：
   - 旅伴拥有独立世界坐标 AI（近战追击、远程风筝、辅助产金、超视野加速回防）及专属机制（冰冻减速、3 倍击退、双发散射、局内掉金币、暗影瞬移、3 穿透）。
   - 被主角按 `J` 敲飞后进入高速旋转过载状态（旋风斩 / 旋转螺旋连射 / 翻滚碰撞）。
   - 实时计算 **原始人、经济系、灵能、剑士、冰霜、深渊** 6 大羁绊并展示 `当前/下一档` 进度胶囊（如 `2/3`、`2/4`）。
3. **实体商店关卡 & 黑市商人**：
   - 波次结束进入 `0.85s` 全图物资磁吸回收并回满血，随后在场内展开 **章鱼老板 + 刷新台 + 3 木箱 + 传送门** 实体商店（商品随波次递增物价）。
   - 概率刷出**黑市商人**，消耗 **钻石**（来自视野外随机宝箱与闪烁蓝光的携钻怪）或 **永久生命上限（`MaxHP`）** 兑换黑市高阶旅伴与遗物。
4. **零外部素材依赖的美术与音效**：
   - `RuntimeSpriteFactory` 程序化生成全套透明像素精灵；自定义 `SpriteHitFlash.shader` 实现不破坏合批的受击纯白闪烁；`AudioManager` 内存实时合成 11 种复古街机音效；`VfxManager` 池化管理脚底阴影与死亡粒子。

---

## 三、 工程架构与测开（SDET）基础设施

```mermaid
flowchart TB
    Core["Core 纯 C# 层 (无 MonoBehaviour)<br/>StatContainer / DamageCalculator / SynergyCalculator / ShopLogic / WaveStateMachine"]
    Gameplay["Gameplay 驱动层<br/>GameManager / PlayerController / CompanionManager / EnemyManager / DropManager"]
    QA["QA & Editor 工具层<br/>RuntimeQAConsole / ErrorLogger / ConfigValidatorWindow / BuildProjectTool"]
    Tests["Unity Test Runner<br/>EditMode (12 项数值与边界单测) + PlayMode (7 项压测/羁绊/Shader/性能基线)"]

    Gameplay --> Core
    QA --> Gameplay
    Tests --> Core
    Tests --> Gameplay
```

- **性能优化**：`ObjectPool<T>` 池化怪物/弹幕/掉落/粒子、`Manager` 集中更新替代独立 `Update()`、场上超过 `100` 枚金币自动合并（Loot Merging）、`250` 怪同屏上限保护。
- **配置防呆校验器与打包门禁**：Unity 菜单 `BizarreBrigade -> QA -> Validate Project Configs`，支持一键检测空字段、重复 ID、负价格、黑市货币一致性、Shader 完整性与 Prefab 组件挂载；并接入 `Build Windows (.exe)` 打包前门禁，校验失败自动阻断出包。
- **实时性能监控与基线导出**：`[F1]` QA 控制台实时展示 FPS、`Mono / Total` 内存及异常计数，支持一键触发 **250 怪 5 秒压测并自动导出性能报告**（`persistentDataPath/QALogs/perf_baseline_*.txt`）。
- **异常处理与容错**：`ErrorLogger` 自动将运行时 Error/Exception 连同当前波次/金币上下文落盘；`SaveManager` 损坏 JSON 自动安全回退。

---

## 四、 打开与打包说明

1. 使用 **Unity Hub** 打开工程目录（适配版本 `2022.3.62f2c1`），直接打开场景 `Assets/_Project/Scenes/CombatArena.unity` 按 **Play** 即可运行。
2. **跑自动化测试**：`Window -> General -> Test Runner`，分别运行 **EditMode** 与 **PlayMode** 全部用例。
3. **打包 Windows `.exe`**：点击顶部菜单 **`BizarreBrigade -> Build Windows (.exe)`**，输出到 `Builds/Win64/`，将整个 `Win64` 文件夹压缩打包即可分享试玩。
