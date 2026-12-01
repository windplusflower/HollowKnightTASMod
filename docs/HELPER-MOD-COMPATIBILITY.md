# TAS 辅助 Mod 兼容清单

适用于 HollowKnightTAS。修改 Mod 开关或增删 Mod 后，请重启游戏使配置生效。

## 一、哪类 Mod 能装，哪类不能装

| 分类 | 适用范围 | 使用建议 |
| --- | --- | --- |
| **可直接安装** | 纯观察 / 纯 UI 展示类（血条、信息面板、碰撞箱等）、不改玩法机制的纯视听/皮肤类、兼容列表中的 ModBoss | 保持默认或按要求选好固定皮肤后即可使用 |
| **需关闭部分功能后安装** | 综合调试、练习与速通辅助类 Mod（如 `DebugMod`、`GodSeekerPlus`、`Benchwarp`、`SpeedRunQoL`、`Custom Knight`） | 保留纯展示或纯视听功能，关闭修改游戏状态、变速、读档、传送与快捷键 |
| **不能安装（已安装请禁用）** | 会接管游戏帧时钟、时间缩放、场景加载流程或存档读写的 Mod（如 `QoL`） | 必须彻底禁用，否则会导致 TAS 失步或报错 |

## 二、必须禁用的 Mod

| Mod | 版本 | 说明 |
| --- | --- | --- |
| QoL | 4.9.0.0 | 与 TAS 的帧时钟和流程控制机制冲突，必须禁用。 |

## 三、可直接启用的纯观察类 Mod

| Mod | 版本 | 说明 |
| --- | --- | --- |
| Enemy HP Bar | 3.1.5.0 | 纯 UI 血条显示，无需关闭任何功能，可直接启用。 |

## 四、需要调整开关的常见辅助 Mod

### Custom Knight 3.5.0.0
- **必须关闭**：`GenerateDefaultSkin`、`SwapperEnabled`、`EnableParticleSwap`、`EnablePauseMenu`、`EnableSaveHuds`。
- **必须开启**：`DisableDirectorySwaps`。
- **使用说明**：录制前先选好固定皮肤；TAS 会自动屏蔽换皮和重载快捷键，无需手动清空按键绑定。

### DebugMod 1.4.10.2
- **常规推荐配置**：
  - **必须关闭**：变速、暂停、逐帧、传送、读状态（SaveState）、无敌、穿墙、无限资源与伤害修改。
  - **界面与热键设置**：关闭 `NumPadForSaveStates`、`TopMenuVisible`、`SaveStatePanelVisible`、`EnemiesPanelVisible`、`ConsoleVisible`；清空热键 `binds={}`，并将 `FirstRun` 设为 `false`。
  - **可以保留**：`InfoPanel`（信息面板）与 `Show Hitboxes`（碰撞箱）属于只读展示，可以开启（建议提前在配置中开好，避免录制时手动点击面板）。
- **在 Studio 中使用自定义按键（`CustomKey`）触发 DebugMod 快捷键时的注意事项**：
  1. **仅修改数值的瞬时功能**（如加魂 `Add Soul`、修改骨钉伤害 `Nail Damage ±4`、无限跳 `Infinite Jump`）：支持从头回放与热回档。
  2. **持续生效的开关类功能**（如无敌 `Invincibility` / `Infinite HP`、无限魂 `Infinite Soul`、穿墙 `Noclip`）：热回档时开关状态会残留，播到原按键帧时可能被再次切换反转，不建议在需要热回档的录制中使用。
  3. **底层机制冲突功能**（`TimeScale` / 逐帧 / `SaveState` / 传送 / 梦门 / 重生 Boss）：与 TAS 底层机制直接冲突，禁止在 TAS 会话中使用。

### GodSeekerPlus 0.25.0.0
- **前置依赖**：必须与 `Osmi`、`Satchel` 一并启用，缺失依赖会导致启动报错。
- **必须关闭（会导致报错、卡顿或热回档状态残留）**：
  - `ColosseumOfFools`、`CreateLag`、`AggressiveGC`
  - `ActivateFury`、`AddLifeblood`、`AddSoul`、`CarefreeMelodyReset`、`P5Health`、所有 `HalveDamage*`
  - `InfiniteChallenge`、`SegmentedP5`、`InfiniteGrimmPufferfish`、`InfiniteRadianceClimbing`、`restartFightOnSuccess`、`restartFightAndMusic`
  - `NoDiveInvincibility`、`NoNailAttack`、`NoNailDamage`、`NoSpellDamage`
- **会改变游戏机制或菜单流程（原版规则 TAS 需关闭；仅限录制与回放配置完全一致的 Mod 环境谨慎使用）**：
  - `FastDash`、`FastDreamWarp`、`FastSuperDash`、`ShortDeathAnimation`、`DoorDefaultBegin`（会改变神居门默认选项，影响菜单输入）、`CorrectRadianceHP`、`KeepCocoonLifeblood`、`ForceArriveAnimation`、`ForceGreyPrinceEnterType`、`UnlockRadiant`、`CompleteLowerDifficulty`、`EternalOrdealPlatform`、`UnlockPantheons`、`UnlockRadiance`、`UnlockEternalOrdeal`、`UnlockAllModes`（会修改全局进度数据）。
  - **特别提示**：`P5Teleport` 与 `MemorizeBindings` 在热回档或切换分支时存在状态残留风险，不建议开启。
- **可以开启（纯视听与 Bug 修复，录制与回放两端保持开关一致即可）**：
  - **视听类（`Cosmetic`）**：`MuteCrowd`、`NoFuryEffect`、`NoLowHealthEffect`、`NoDefendersCrestEffect`、`UseOwnMusic`、`MorePantheonCaps`（本地顶盖记录不会随分支回滚）。
  - **修复类（`Bugfix`）**：`CameraKeepRumbling`、`CrossingOoma`、`GodTamerBeastRollCollider`、`GreyPrinceNailSlamCollider`、`HUDDisplayChecker`、`TransitionDeath`。

### Benchwarp 3.2.6.1
- 支持部署椅子重生及热回档。
- 录制正式原版规则 TAS 时，建议关闭 `ShowMenu`、`EnableDeploy`、`DoorWarp`、`EnableHotkeys`、`LegacyHotkeys`、`UnlockAllBenches`、`ModifyVanillaBenchStyles`，并确保录制起点位于原版真实椅子存档。

### SpeedRunQoL 0.6.1.0
- 遵循与 `DebugMod` 相同的原则：关闭所有修改类功能并清空全部热键。
- 不要开启房间/位置/状态加载、斗兽场波次跳转、碰撞修改、梦门无敌、遮幕隐藏和视觉状态切换。

## 五、ModBoss 兼容情况

### 哪类 ModBoss 能兼容
- **通常可完全兼容**：基于游戏常规逻辑与主线程随机数实现、不跨场景残留自定义状态的 ModBoss，一般同时支持从头回放与热回档。
- **可能仅部分兼容（热回档有偏差）**：若 ModBoss 跨场景保留了未重置的内部计数器或状态，或使用第三方框架修改了进战加载流程，热回档后可能出现轻微或明显的 RNG 偏差；此类 ModBoss 仍建议以**从头完整回放**结果为准。
- **容易失步的情况**：使用基于时间的随机种子、自定义随机算法或后台多线程逻辑的 ModBoss，容易导致回放不同步。

### 已实测 ModBoss 列表

| Mod | 版本 | 兼容结论 |
| --- | --- | --- |
| TribeOfBattle | 1.2.0.0 | **完全兼容**：支持从头回放与热回档。 |
| Shade Lord | 1.0.0.1 | **完全兼容**：支持从头回放与热回档。 |
| Pale Prince | 2.1.0.0 | **完全兼容**：支持从头回放与热回档。 |
| 永恒之光 | — | **兼容**：支持常规战斗录制与回放，无额外关闭项。 |
| 嫉妒的马尔穆 | — | **兼容**：支持常规战斗录制与回放，无额外关闭项。 |
| Pale Court | 1.1.1.7 | **基本兼容**：从头回放正常；热回档时受 Mod 自身跨场景音频计数器限制，可能存在极轻微的 RNG 计数偏差。 |

## 六、通用注意事项

- **不要混用 Mod 环境回放旧序列**：增删 Mod 会改变游戏初始化与随机数调用顺序，旧序列可能无法在新的 Mod 组合下复现；请在固定好 Mod 配置后再录制并验证回放。
- **随机数限制**：TAS 会接管常见主线程随机数，但第三方 Mod 若使用基于时间的随机种子、自定义随机算法或多线程调度，仍可能导致回放不同步。遇到不同步时，建议先关闭非必要 Mod 排查。
- **覆盖范围说明**：以上清单基于常见场景与功能整理，未列出的 Mod 可参考开头分类原则自行判断。
