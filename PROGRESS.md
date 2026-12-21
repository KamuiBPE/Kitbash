# 进度记录（PROGRESS）

> 每个工作段结束时更新；下一段开工先读这个文件即可恢复上下文。

## 当前状态

- **日期**：2026-12-12
- **里程碑**：M0–M8 ✅ → v1.1 / v1.2 反馈修正 ✅ → **v1.3 第 8 条美术替换 ✅ → v1.4 第 16 条 UI 翻新 ✅（IMGUI → uGUI + TMP）**
- **构建**：`Build/Windows/Kitbash.exe`（Unity 6000.3.23f1，Windows x64）
- **交付**：`Build/Kitbash_v1.4_win64.zip`；验收说明见 demo策划文件/Kitbash_验收说明_v1.0.docx（**未更新到 v1.4**）

## v1.19（第十轮补丁，2026-12-21，背包右键菜单「销毁」的毁字显示成 □）

- 根因：不是描边/UI 布局问题，而是像素字体 `Assets/_Project/Resources/Fonts/ark12.ttf`（Ark Pixel 12px Prop zh-Hans，版本 2026.11.10）的 cmap **没有 U+6BC1「毁」的字形**（相关繁体/异体 U+6BC0「毀」、U+71EC「燬」、U+8B6D「譭」也没有）。`ArkPixel12.asset` 是 Dynamic 字体资产，缺失字形时只能向源 TTF 取，取不到就画 TMP 的替换方框，所以「销毁」显示成「销□」。
- 扫描全部运行时代码的字符串字面量（392 个非 ASCII 字符）：UI 中唯一缺字形就是「毁」，出现在背包右键菜单的 `Destroy` 按钮文本与背包底部操作提示两处。Editor 校验日志里的「摇/概/然」缺字形只是 `Debug.LogError` 纯文本控制台输出，不走 TMP，不影响游戏画面。
- 修复：`InventoryUI` 的右键菜单按钮「销毁」→「**丢弃**」，底部提示「可销毁/出售」→「可丢弃/出售」（丢、弃、出、售均在字库中；同样两字，按钮宽度不变，像素字体风格一致）。`UIFont.cs` 顶部加字形注意事项，防止后续文案再用到缺字。
- 验证：`BuildResult=Succeeded errors=0`；重新扫描运行时 UI 字符串缺字形 0；`-autotest` 36 张全部通过、round10 回归日志不变；`16_inventory` 截图底部提示已完整显示「丢弃/出售」。如果以后一定要求显示「销毁」原词，需要给 TMP 增加含该字形的 fallback 字体（会与位图字体风格不一致）或重制字库，本次为保持像素字体统一采用同义词。

## v1.18（第十轮反馈，2026-12-21，共 7 条）

### #1 手持武器挂点更贴近角色

- `GameBootstrap.SetupWeapon`：挂点 `(12/32, 3/32)` → `(10/32, 0)`，即**往左 2 个像素、往下 3 个像素**，仍落在 32 PPU 整数像素网格上（`WeaponView._basePosition` 自动跟随，旋转抖动不出缝）。
- 实测日志：`round10 weaponAnchor local=(0.3125,0.0000) expected=(0.3125,0.0000) ok=True`。

### #2 清理遗留的菱形 Boss 占位（现用开源 Boss 不动）

- 遗留品来源：`LevelBuilder.BuildLevel` 里旧的 `if (graph.BossId >= 0)` 段会在 Boss 房中心额外生成一个名为 `BossPlaceholder`、放大 2 倍的 `PixelArt.BossSprite()`（M2 时代自绘的红色菱形恶魔占位）；真正的 Boss 是 `GameBootstrap.CreateBoss → PixelArt.BossSpriteBig()` 读取 `Resources/Art/Boss/boss.png`（DCSS CC0 开源图，64×96），两套同时存在，所以游戏里能看到重叠的菱形旧图。
- 删除：`LevelBuilder` 的 `BossPlaceholder` 生成块；`PixelArt.BossSprite()`（旧 32×32 自绘红色菱形，删除后全工程无引用）；`LevelBuilder.cs` 文件头注释同步去掉“Boss 占位”。
- **未动**：`Resources/Art/Boss/boss.png` 及 `.meta`、`Tools/dcss_source/boss.png`、`PixelArt.BossSpriteBig()`（含其缺失时的红黑兜底）、`GameBootstrap.CreateBoss/OnBossDefeated/UpdateBossBar`、`EnemyRoom.BossBrain`、`BossHealth` 与所有 Boss 战逻辑。
- 实测日志：`round10 boss legacyPlaceholderGone=True currentBossPresent=True`；`22_boss_fight` 截图只剩开源 Boss。

### #3 装备格只能装自己部位的部件

- `InventoryModel.SwapEquipped(a,b)`：先校验交换后两件都能回到自己 `PartInstance.Slot` 对应的格子，否则返回 false 且不改动武器；正常数据下不同部位之间一律拒绝（`EquipFromBag` 原本就校验 `incoming.Slot == slot`，保留）。
- `InventoryUI.OnEquipClicked`：已选中一件装备时，点同一格 = 取消选中；点别的装备格 = 拒绝互换并保留原选中，不再调用无校验的交换。
- `WeaponRuntime.RestoreSlotOrder()`：把四个部件按各自 `Slot` 放回对应格；`GameBootstrap.ApplySave` 读档时调用，自动修复旧版本跨格互换写进存档的错位武器。
- `WeaponValidation.CheckEquipSlotRules`：验证末件不能进首格、正确部件可装、首↔末/中↔后被拒且装备栏不变、旧错位武器可复位，失败 0 项。

### #4 攻速改为缩短「普攻后摇」与「重击蓄力时间」

- `PlayerCombat.SpeedMul = clamp(AspdPercent/100, 0.2, MaxAttackSpeedMul=2.0)`：攻速上限仍封顶 200%。
- **只缩短两处**：`EffectiveNormalRecovery = NormalRecovery(0.3s) / SpeedMul`；重击蓄力门槛 `EffectiveChargeStartTime = ChargeStartTime(0.5s) / SpeedMul`、蓄满跨度 `EffectiveChargeFullSpan = ChargeFullSpan(1.0s) / SpeedMul`（100% 攻速时 0.5s 起蓄、1.5s 蓄满；200% 时 0.25s 起蓄、0.75s 蓄满）。
- 前摇 / 挥砍 0.16s / 戳刺 0.15s / 点按重击 0.3s / 点按重击后摇 0.3s 都是固定时长，不再除 SpeedMul；`ThrustBurst` 连刺间隔也恢复固定 0.28s（不再被攻速改变）。实际蓄力用按下右键时的 `_chargeAspdMul` 快照计算，命中/蓄力比例公式同步用缩放后的门槛与跨度。
- 实测日志：`aspd100 recovery=0.300s chargeStart=0.500s chargeSpan=1.000s busy=0.667s | aspd140% recovery=0.214s chargeStart=0.357s chargeSpan=0.714s busy=0.576s faster=True`；`aspdCap rawAspd=240% mul=2.00 recovery=0.150s chargeStart=0.250s chargeSpan=0.500s`。特效仍对准固定挥扫的中点。

### #5 Shift 冲刺无敌帧

- 排查结论：**原先实际没有无敌帧**。`PlayerController.IsInvulnerable => _dodging` 这个属性从未被读取，`PlayerCombat.TakeHit` 只检查自己的 `_invulnUntil` 与 `HolyStance`；所以 Shift 冲刺期间敌人的 `TakeHit` 仍会扣血（冲刺贴图时长 `dodgeDuration=0.28s` 只是位移/动画）。
- 修复：`PlayerController` 新增 `DodgeInvincibleDuration = 0.5f` 与 `_dodgeInvulnUntil`，`TryDodge()` 成功启动冲刺时写入 `Time.time + 0.5s`，`IsInvulnerable => Time.time < _dodgeInvulnUntil`；`PlayerCombat.IsInvulnerable` 加入 `Controller.IsInvulnerable`，`TakeHit` 统一走它。`PlayDashPose`（技能贴图）不会触发无敌。
- 实测日志：`invulnAtStart=True blockedAtStart=True stillInvulnAt0.30s=True blockedAt0.30s=True expiredAt0.562s=True hurtAfterExpire=True`：位移 0.28s 结束后仍无敌到 0.5s，之后才正常受伤。

### #6 地板/围墙压暗降饱和 + UI 字体黑色描边

- `Resources/Art/Tiles/` 的 `floor_0..3`、`wall_0..3`、`corner.png` 九张自绘砖块按 HSV 统一调色：饱和度 ×0.72、明度 ×0.74（色相/图案/透明通道不变）。地板均值 S 0.657→0.474、V 0.889→0.659；围墙 S 0.246→0.179、V 0.743→0.550。作者原始自绘源文件（demo策划文件/自绘素材）未改，只改了游戏内使用的 Resources 拷贝。
- 新增 `UI/UITextOutline.cs`：项目字体是 TMP 位图着色器（TMP_Bitmap-Mobile，不支持 SDF `_OutlineWidth`），所以用 8 个方向的 1 像素近黑 `TextMeshProUGUI` 副本垫在主文字后面并实时同步文本/字号/对齐/RectTransform；`UIBuilder.Label(..., bool outline=false)` 增加可选描边，主文字隐藏/清空/销毁时副本同步隐藏/销毁。
- 已启用：HUD 全部文字（血/技力/回血数字、面板数值、初始房提示、层数/金币、交互提示、Boss 血条文字、倒下提示）以及背包标题/数值行/操作提示（这些直接压在地图或背景上）；菜单/对话框等浅色面板上的深色字保持原样。
- 实测：`round10 weaponAnchor ... hudTextOutlines=7`（初始房当时可见的 7 个描边组件；Boss 条/提示/倒下节点尚未激活属正常）；`01_lobby_sword`、`05_enemies`、`16_inventory` 截图确认黑色描边清晰且无重影。

### #7 怪物受击闪白延长、击退距离 ×1.6

- `CombatTarget.FlashDuration`：0.1s → **0.3s**（延长 0.2s，公开常量供校验）。
- `PlayerCombat.KnockbackDistance`：`6/32 = 0.1875` → `6/32 × 1.6 = 0.3` 世界单位（公开常量）；`CombatTarget.ApplyKnockback` 的 0.12s 击退时长不变，所以击退速度与总位移同步 ×1.6。
- 实测日志（混搭武器普攻命中木桩）：`hitFlash whiteAtHit=True stillWhiteAt0.20s=True restoredAfter0.30s=True knockbackMoved=0.283units`（0.3 为理论位移，按帧步进实测 0.283；旧值同测法约 0.177）。

### 验证（v1.18）

- 构建 `BuildWindows`：`BuildResult=Succeeded errors=0 size=110325665`。
- `WeaponValidation`（新增 `CheckEquipSlotRules`）：失败 0 项；`CombatValidation`（新增蓄力/后摇缩放、冲刺无敌帧、闪白、击退断言）：失败 0 项。
- `-autotest`：36 张截图全部通过，无脚本异常/警告、无缺素材提示；第九轮 round9 六项回归日志全部保持 True。
- `-menutest`：通过，`00_mainmenu.png` 正常、Player.log 无缺素材/异常。

## v1.17（第九轮补丁，2026-12-21，清理缺素材黄色警告）

- 现象：编辑器 Console / Game 视图底部出现 `[PixelArt] 缺少素材 Resources/Art/Props/portal，回退程序化占位图`；autotest 还会额外报 `dummy`、`pedestal`。这不是报错也不是缺了必需资源——`portal`（大厅/出口传送门，16×16 青色菱形）、`dummy`（练习木桩，32×32 木柱+草靶）、`pedestal`（商店展示台，16×16 石台）一直是程序化占位图，作者尚未自绘对应 PNG；`LoadArt` 把「可选覆盖素材」和「必需素材」都当成缺失来警告了。
- 修复：`PixelArt.LoadArt(resourcePath, warnIfMissing = true)` 增加可选开关；`PortalSprite` / `DummySprite` / `PedestalSprite` 以及旧静态篝火覆盖 `CampfireSprite` 走 `warnIfMissing: false`，缺失时安静回退。真正必需的素材（地板/墙/角色/武器/宝石/敌人/Boss/自绘道具等）缺失仍会照常警告。作者以后把 `portal.png` 等放进 `Resources/Art/Props/`，无需改代码就会自动优先使用。
- 验证：`BuildResult=Succeeded errors=0`；`-menutest` 的 Player.log `缺少素材` 计数 0；`-autotest` 36 张全部通过，Player.log `缺少素材` 计数 0、无脚本异常/警告，round9 日志与 v1.16 一致。

## v1.16（第九轮反馈，2026-12-21，共 4 条）

### #1 横扫/挥砍特效不再抢在动作前面

- `WeaponView.PlaySwing`：改为**以瞄准方向为扇形中线**起手（起手 = 瞄准方向 − 半弧，挥到一半正指瞄准方向，收手 = +半弧）；正/反手交替都扫同一个扇区，和 `CombatVisuals.Slash` 的居中扇形完全重合。`PlayThrust` 会清掉残留挥砍进度。
- `PlayerCombat.NormalAttackStep`：`PlaySwing` 后先等 `挥扫时长 × 0.5` 才 `HitSector + Slash`；扇形淡出时长 = 本次挥扫时长（攻速越快同步变短），不再固定 0.18s。
- 长枪前两段戳刺：命中挪到 `PlayThrust` 正弦位移的峰值（`戳刺时长 × 0.5`），按第七轮 #1 仍不画扇形。
- `HeavyTapRoutine`：0.3s 金色挥扫，挥到一半（0.15s）才命中 + 金扇 + 巨斧裂痕，挥完再做 0.3s 后摇（总时长仍 0.6s）。
- `ChargedHeavyRoutine`：骑士剑月牙剑气 / 巨斧砸地都等挥到一半才生成（0.2s 挥扫的 0.1s / 0.25s 挥扫的 0.125s）；圣剑仍是落地瞬间结算。

### #2 普攻每段固定 0.3s 后摇 + 攻速上限

- 三套武器普攻统一节奏：**前摇（攻速缩放）→ 挥扫/戳刺动作（攻速缩放）→ 动作过半命中+特效 → 动作做完 → 固定 `NormalRecovery = 0.3s` 后摇**。`_busy` 覆盖整段（含后摇），狂点左键不会压缩任何一段。
- `SpeedMul = clamp(AspdPercent / 100, 0.2, MaxAttackSpeedMul=2.0)`：攻速最多把前摇/动作压到 200%；0.3s 后摇不吃攻速。
- 连招 0.5s 窗口改从「后摇结束、真正能再出手」时开始计时（否则会被后摇吃掉）。
- 左键在普攻出招期间仍会被记住：`AttackBufferWindow = 0.25s` 内、后摇快结束时的那次点击，会在后摇走完立刻接下一段；更早的点击作废。缓存只影响衔接，不会让下一段早于后摇结束。
- 实测（100% 攻速、首=巨斧）：起手到白扇 0.278s；整段 busy 0.667s；出特效后到可再出手 0.389s（剩余半程 0.08 + 后摇 0.30 + 帧对齐）。

### #3 恢复「首/中/后/末各管一招」

- `WeaponRuntime`：新增 `TypeAt(slot)`、`NormalAttackType`（首）、`HeavyAttackType`（中）、`SkillQType`（后）、`SkillEType`（末）；按**装备位置**取类型，不看 `PartInstance.Slot` 字段。
- `PlayerCombat`：删掉只看 `Parts[0]` 的 `CurrentWeaponType/GetProfile`，所有模组改问 `PartWeapon(slot)`：普攻（段数/扇形/前摇/动作）用首部；点按重击、蓄力重击（剑月牙/枪连刺/斧砸地）用中部；Q（剑增伤/枪攻速/斧额外裂痕）用后部；E（剑圣剑/枪圣枪形态/斧三裂痕）用末部。
- E 的 5 点技力优惠改看骑士形态 buff 本身（`Time.time < _damageBuffUntil`，由后部骑士剑的 Q 开启）；`FreeSkills` 初始房免费不变。
- 圣枪形态（末部长枪的 E 开启）仍会把普攻替换成 `HolyDash`，是形态特例，不是部位路由。

### #4 骑士剑 E 圣剑放大与圆形范围

- 拼剑显示倍率 `HolySwordDisplayScale`：1.6 → **1.92**（×1.2）；`TipInset` 自动跟倍率，剑尖仍精确落在鼠标点（日志 target == tip）。
- 金色十字 `HolySwordCrossSize`：3.2 → **6.4** 世界单位（原两倍，64px 贴图最终缩放 3.2）。
- 伤害圆 `HolySwordDamageRadius = CrossSize / 2 = 3.2`：圆心 = 圣剑落点（剑尖/鼠标点），直径 6.4 = 十字长和宽。`HitCircle` 改走 `DamageMath.InCircle`（含边界严格圆形）。

### 验证（v1.16）

- 构建 `BuildWindows`：`BuildResult=Succeeded errors=0`。
- `WeaponValidation`：新增 `CheckPartRoleMapping`（四位置全不同的两把拼装武器 + 三把纯武器 + 交换位置），`失败 0 项`。
- `CombatValidation`：新增后摇/攻速上限/圣剑倍率/十字 6.4/半径 3.2/圆内外与边界断言，`失败 0 项`。
- `-autotest`：**36 张**截图全部产出，新增 `09a_hybrid_normal_axe_ring`、`09b_hybrid_holy_sword`；无异常。日志：
  - `spear 3-hit hp 88 -> 76`（新节奏下长枪三段仍全中）
  - `round9 hybrid parts head=Axe mid=KnightSword rear=Spear tip=KnightSword`
  - `round9 normal head=Axe fxDelay=0.278s busy=0.667s afterFxToReady=0.389s hitFront=True hitBack=True spamIgnored=True`
  - `round9 heavyTap mid=KnightSword fxDelay=0.167s busy=0.625s afterFxToReady=0.458s goldFan=True noAxeCrack=True`
  - `round9 chargedHeavy mid=KnightSword crescentDelay=0.111s spawned=True`
  - `round9 skillQ rear=Spear aspd 100->140 tech 20->10 ok=True`
  - `round9 skillE tip=KnightSword holyBefore=False holySpawned=True noExtraCrack=True`
- `-menutest` 通过（`00_mainmenu.png`）。

## v1.15（第八轮反馈，2026-12-17，共 4 条）

- 删掉火把与所有相关代码/资源（`LevelBuilder.SpawnTorches`、`WarmLight`、`PixelArt.TorchSprite/GlowSprite`、`Props/torch.png`），不再有局内暖光滤镜；篝火只保留 4 帧动画（`World/LightFx.cs` 只剩 `CampfireAnim`）（#1）
- 初始房侧厅上下墙起点 `vx` → `vx+1`，不再有门洞上下各突出一块砖（#2）
- 初始房内所有武器技能（Q/E）不消耗技力：`PlayerCombat.FreeSkills`，`EnterLobby` 置 true、`LoadLayer` 置 false、读档回初始房也置 true（#3）
- 圣枪形态下的特殊攻击 `HolyDash` 改成和冲刺一样的表现：同样时长/速度（直接读 `Controller.dodgeDuration/dodgeSpeed`）、冲刺贴图、逐帧位移 + 防穿墙、朝鼠标方向；`ThrustBurst` 也统一用冲刺参数（#4）
- 构建 Succeeded errors=0；autotest 34 张；日志 `lobby free skill tech 20 -> 20`；无异常

## v1.14（第七轮反馈，2026-12-17，共 8 条）

- 长枪普攻：第一、二段戳刺不再画扇形特效；**第三段改成横扫**（武器旋转同骑士剑普攻 + 扇形判定 + 白色扇形特效）（#1）
- 长枪 E：改成 **4 次朝鼠标方向的冲刺式突刺**——角色用冲刺贴图、连人带武器向前冲，每一下重读鼠标方向；撞墙/撞到带碰撞体的目标会停在前面（`PlayerController.PlayDashPose`，不加无敌、不耗冲刺次数）（#2）
- 去掉 HUD/背包文字后的半透明深色垫条（截图里的「条形暗部」就是它），不是光影滤镜的问题（#3）
- 小地图玩家黄点 `SetAsLastSibling`，不再被房间/通道盖住（#4）
- 宝石悬停提示：名字后面带效果（如「攻击宝石：攻击+3」），文本框宽度按文字自适应，去掉多余空格（#5）
- 冲刺手感：`dodgeDuration` 0.4→0.28（滑行距离 -30%），`acceleration` 40→60，`deceleration` 55→80（#6）
- 远程预警重做：**两条红色平行线夹住 10×1 单位（320×32px）攻击道 + 中间红色滤镜逐渐变深**，到最深同一帧出箭；弓箭手跟踪玩家方向，Boss 弹幕 8 个方向同样处理（`CombatWarnings.RectDirection / RectTrack`）（#7）
- 验证：构建 Succeeded errors=0；autotest 34 张（新增 `08c_spear_sweep`，日志 `spear 3-hit hp 88 -> 76` 确认三段全命中）；menutest 通过；无异常（#8 push）

## v1.13（第六轮反馈，2026-12-16，共 23 条）

### 战斗 / 数值

- 圣剑下落放大倍率 2 → **1.6**（#1）
- 金币三档区间各 **-5**：5~15 / 15~30 / 35~55（#2；`LootValidation` 期望同步换算）
- 击杀回能 5 → **2**，重击命回能 2 → **1**（#5）
- 小怪伤害判定半径整体 **×0.9**：近战扇形 1.62 / 冲撞 0.99 / 炸弹 1.44（#7，预警同步缩小）
- 近战攻击前**不再染红身体**，改为扇形预警：90° 边框 + 由内向外长满的红色内扇，挥出瞬间与边框重合（#8）
- 远程预警重做（#16）：弓箭手用**跟踪玩家的红色瞄准线** + 目标圈；炸弹/Boss 砸地用**圆形预警**（外圈 = 爆炸半径，内圆随倒计时长满）
- 巨斧 / E 技能裂痕换作者自绘 `FX/crack_0.png`（80×32 裂纹链）（#20）

### 怪物 AI / 刷新

- 房间同时最多 **4~6 只**，存活 ≤ 4 才补充剩下的；出场前 `SetActive(false)`（连贴图都不出），出生点离玩家 ≥ 4 单位（#4）
- 走位更活（#6）：移动叠加横向 sin 摆动、停步时绕玩家侧移；速度不变
- 远程弹道（弓箭手 + Boss 弹幕）换自绘 **32×32 箭矢**贴图（#9）

### 角色动画（#17/#18/#19）

- 冲刺替代翻滚：四向冲刺贴图，冲刺期间保持、结束才回跑动
- 站立 8 帧呼吸，朝向沿用最后一次移动/松手方向
- 四向 8 帧奔跑，斜向一律优先左右
- 素材来自作者 `走 / 站立呼吸`（768×80 → 8 帧 96×80）与 `冲刺`（32×32），导入时已切好进 `Resources/Art/Player/`

### 画面 / 素材

- 地板（木制）、墙壁（砖）、墙角换作者 32×32（#11）
- 宝箱（开/关切图）、商人、篝火（4 帧循环动画）、帐篷 64×64、宝石、锁换作者素材（#12/#21/#23）
- 房间围墙上随机 2~4 个火把 + 暖光滤镜（`World/LightFx.cs`）：圆形柔光，范围缓慢忽大忽小、亮度不变；底图不加暗角（#13）
- 商人营地：帐篷在商品右边、篝火在帐篷下面、商人在篝火右边（#21）
- 手持武器挂点左移 6px：0.5625 → 0.375（#10）
- 背包悬停文本框右移两个中文字符：+24（#3）

### UI

- 全局颜色换成浅蓝灰（与背包 UI 同色系）：面板/按钮/文字/商店/结算/小地图/角色面板/设置（#14）
- 主菜单重做（#14/#15）：浅蓝灰底 + 左右装饰——随机 34px 完整武器（白色柔光）+ 3 颗随机宝石（主题色柔光），sin 上下漂浮
- 背包（#21/#22）：直接用作者 640×360 整屏底图；内框 16px、外框 20、间距 4、装备格外框 42、宝石槽 22；**6 列 × 10 行**（BagWidth 5→6）；图标 16px；圆角悬停/选中高亮；10px 图标弃用，掉落/商品台统一 16px

### 验证

- 构建 `BuildResult=Succeeded errors=0`
- `-autotest` **33 张**截图（新增 `15_merchant_camp`、`31_warnings`）+ `-menutest` 主菜单截图
- 已知未在自动截图里覆盖的：真实鼠标悬停高亮 / 文本框偏移 / 弹道与瞄准线的手感

## v1.12（第五轮反馈，2026-12-12）

### 本轮改动

- **月牙剑气**（#1）：贴图 32×32 → **64×64（原尺寸 2 倍）**、凸面朝鼠标、**全不透明**；射程 160 → **320 px**、速度不变；
  沿途每个敌人各结算一次，**碰到怪不消失**，飞到终点才销毁
- **圣剑下落**（#2）：用自绘 `sword_head/mid/rear/tip_34` 拼成整把剑，每片 `flipY`（= 整把剑倒转、剑尖朝下），
  整体放大 **2 倍**（素材 34×4=136px → 8.5 世界单位高；拼图底边 8px 留白已补偿）；**剑尖落点 = 鼠标点**，
  伤害延迟到落地那一帧结算；落点画金色十字，**中心 = 剑尖落点、边长 = 伤害圆直径 3.2 单位**
- **巨斧裂痕**（#3）：换 OpenGameArt CC0 `crack_0/1`（出处见 `Art/DCSS_TILESET_LICENSE.md`），
  沿攻击方向按 0.78 单位间距叠块 + 随机旋转缩放，停 2.4s 淡出；
  **点按重击（4.5 单位）/ 蓄力砸地（7）/ E 技能（3 方向 × 7）** 三处都接上
- **死亡重置**（#4）：死亡金币归零；右上角层数在**初始房**（含死亡复活后）显示「初始房」，不再残留「第 N 层」
- **Boss 血条**（#5）：新增 `UpdateBossBar()`，只在玩家进入 Boss 房时挂 HUD 血条，第三层落地不再挡视野
- **背包页对称**（#6 前置）：宝石包 x 520 → 517、宝石槽左列 269 → 287（关于 x=320 镜像对称），
  槽上下改 y+3 / y+19 在 34px 装备格里居中

### 本轮验证

| 项 | 结果 |
|---|---|
| 构建 | `BuildResult=Succeeded errors=0` |
| `-autotest` | **31 张截图全过**；新增 `24_death_lobby` / `25_crescent_wave` / `26_holy_sword_fall` / `27_holy_sword_cross` / `28_axe_tap_crack` / `29_axe_slam_crack` / `30_axe_skill_e_crack` |
| 死亡重置 | `[AutoTest] death gold=0 layerLabel='初始房' goldLabel='金币 0'` |
| 剑尖落点 | `[HolySword] target=(28.97,-0.18) tip=(28.97,-0.18)` |
| Boss 血条 | `21_boss_near` 无血条 / `22_boss_fight` 有 `Boss 500/500` |

## 已完成

- M1–M5：骨架、地图、武器背包、战斗、掉落/宝箱/商店/出售
- M6：
  - 四种小怪：近战（红光前摇劈砍）、持盾（正面免伤、红路径冲撞、未命中摔倒 1 秒）、投弹（2 秒同心圆后爆炸）、弓箭（红线瞄准后射击）
  - 房间级激活：怪物在层加载时生成但不行动，玩家进入房间才激活，激活时把贴脸怪推到 2.5 格外（10.2）
  - 小怪数值：20/30/40 血、5/8/11 攻，每间 8~12 / 12~16 / 16~20 只，四种类型至少各两只
  - Boss：第三层专属房，500 血 / 15 伤，追踪 + 范围砸地；顶部 Boss 血条；击败后弹窗（继续游玩=大厅重生，主菜单=重开）
  - 玩家死亡：停控 1.5 秒、显示 YOU DIED、回大厅复活
  - 掉落接入：小怪/Boss 死亡走 M5 的掉落表

## 验证结果

| 项 | 结果 |
|---|---|
| 房间激活 | ✅ 进入小怪房后 `activated=True`，本层 9~12 只怪 |
| 四种小怪 | ✅ 截图可见红/灰/紫/绿四种，持盾有盾、弓箭有弓、投弹有炸弹 |
| Boss | ✅ 500/500 血条，红黑恶魔占位，砸地范围攻击 |
| 胜利弹窗 | ✅ BOSS DEFEATED + CONTINUE / MAIN MENU |
| 死亡流程 | ✅ 玩家死亡停控并回大厅复活（代码路径） |
| 掉落 | ✅ 小怪/Boss 死亡掉落，日志多次 `[Loot] kill drop` |
| 回归 | ✅ 背包/地图/商店/宝箱/门洞全部仍通过 |

## 待办（按顺序）

1. **M7 正式 UI**：像素中文字体、主菜单、局内 HUD、暂停/设置/角色面板/背包正式皮肤、大地图、加载动画、雾化背景、对话框
2. **M7 存档/暂停**：Save/ JSON、界面打开全停（10.5）
3. **M8**：数值平衡、手感（顿帧/震屏/命中反馈）、CREDITS、zip 打包与验收说明

## 已知问题 / 技术债

- Boss 只有砸地一招，技能组与第二阶段未做。
- 小怪前摇提示用颜色/程序化线条，未做正式像素特效。
- 敌人没有寻路，靠房间夹取避免出界；可能卡墙角。
- 玩家死亡回大厅而不是失败结算界面（正式版按策划案给失败弹窗）。
- 背包/商店/HUD 仍是 IMGUI 调试皮肤；中文未接入。
- 切换武器不清空增益（仅调试键）。

## 自补数值（doc 未规定、Agent 补全）

| 项 | 值 | 说明 |
|---|---|---|
| 玩家移动速度 | 3.5 单位/秒 | 待手感测试 |
| 闪避速度 | 9 单位/秒 | 0.8s 无敌 |
| 回血量 | 50% 上限 | 策划案未给 |
| 小怪每间数量 | 8~12 / 12~16 / 16~20 | 策划案 |
| Boss 招式间隔 | 3.6 秒 | 自补 |
| 掉落散落/磁吸 | 0.8 / 2.5 格 | 自补 |

## M7a 补充（2026-12-11 晚）

- 像素中文字体：Ark Pixel 12px zh_hans（OFL 1.1）放入 Resources/Fonts/ark12.ttf，MenuUI 全中文
- 主菜单（9.2）：Kitbash 标题、开始 / 新游戏或继续 / 设置 / 退出
- 暂停（9.4）：继续 / 保存 / 设置 / 主菜单 / 退出，打开时 timeScale=0、HUD 隐藏
- 设置（9.5）：完整按键表，返回
- 角色面板（9.7）：生命/攻击/攻速/防御/吸血 + 关闭
- 存档（10.4）：Save/save.json（Newtonsoft），含种子/层/金币/武器四部位/两个背包/技力/回血/血量/位置/是否在大厅；读档验证通过
- 阶段管理：MainMenu / Playing / Paused / Settings / CharacterPanel；-menutest / -uitest / -loadtest 三个自动截图模式

### M7a 验证

| 项 | 结果 |
|---|---|
| 主菜单 | ✅ 中文像素字体正常，0 缺字 |
| 设置/角色面板 | ✅ 中文表头与数值正确 |
| 存档文件 | ✅ 1053 字节 JSON，含武器四部位 |
| 读档 | ✅ phase=Playing、layer=1、HP 20/20、回到大厅 |

## M7b 补充（2026-12-11 晚）

- 正式 HUD（9.3）：生命/技力/回血充能三条 + 面板数值 + 层数 + 金币（小地图下方）+ Boss 血条 + 蓄力条 + 交互提示，全中文
- 背包/商店/胜利弹窗/大地图全部中文化（Ark Pixel），雾化背景用低分辨率噪点 + 暗罩实现
- 加载动画（10.1）：白屏 + 中央偏下进度条，进入地牢/下一层/读档时显示 0.7 秒，期间屏蔽输入
- 修正中文花屏：IMGUI 文本矩形高度不足以容纳 24px 像素字体导致裁切，统一加高后正常
- 字体预热尝试后关闭（避免动态图集重建），改为双线性采样

### M7b 验证

| 项 | 结果 |
|---|---|
| HUD 中文 | ✅ 生命/技力/回血充能/面板/层数/金币 全部清晰 |
| 背包中文 | ✅ 标题、分区、统计、底部提示全部中文；雾化背景生效 |
| 商店中文 | ✅ 商店标题、价格/金币、购买/取消 中文 |
| 中文花屏 | ✅ 已修复（矩形高度问题） |
| 回归 | ✅ 23 张自动冒烟截图仍通过 |

## M8 收尾（2026-12-11 晚）

- 物品名中文化：骑士剑/长枪/巨斧、首/中/后/末、8 种宝石中文名（商店/背包/提示统一）
- Boss 增加第二招：环形 8 发弹幕（7 秒一次），与砸地交替
- 加载动画修正：盖在 HUD 之上，白屏期间隐藏 HUD
- 最终打包：Build/Kitbash_v1.0_win64.zip（37.5 MB，含 README_操作说明.txt）
- 验收文档：demo策划文件/Kitbash_验收说明_v1.0.docx（功能对照/自动化记录/已知简化/素材许可）
- 全量回归：-autotest 23 张截图通过；地图 900 层 / 掉落 10 万次 / 武器规则 / 战斗数学 全部 0 失败

### v1.0 已知简化（已在验收文档列明）

1. 房间/通道尺寸取策划案范围子集（12–16×10–13、通道 12–16）
2. 小地图符号用字母 S/E/M/C/B，正式图标待美术
3. 背包只做点选放置，长按拖拽未实现；雾化为噪点近似
4. 商店悬停 tooltip 用购买对话框详情代替
5. Boss 自绘占位、两招；圣枪冲刺为短距瞬移
6. 角色/小怪/地砖/UI 皮肤为程序化占位

## 反馈修正 v1.1（2026-12-11 晚）

根据试玩反馈：
- 移动手感：改为加速度/减速度（起步 30、急停 45），速度用 MoveTowards 逼近，消除“僵硬瞬停”
- 翻滚：时长与无敌帧改为 0.4 秒，位移 4 格；翻滚期间整张贴图绕 Z 轴旋转一圈
- 角色表现：去掉四向朝向，只保留正面视角；移动时 4 帧踏步动画
- 背包小格：改用作者提供的 10×10 部件图（掉落物同款），装备大格仍用 34×34
- 局内 HUD 文字放大到 3 倍（24→72px），血条/技力/回血条同步加高；背包/商店/结算文字也整体加大
- 参考：Celeste 开源代码中“速度逼近 + 少量加速度/减速度”的移动手感处理（github.com/NoelFB/Celeste）

## 反馈修正 v1.2（2026-12-11 夜）

按第二轮试玩反馈：
1. HUD 三条恢复原尺寸，条内文字 14px；其他局内文字改为 36px（1.5 倍）
2. 背包 UI 2 倍（标题 72、正文 48、提示 24）
3. 死亡时清空当前层与所有敌人/炸弹/箭矢，回初始房复活
4. 炸弹小怪只在 7 格内投弹
5. 装备栏部件悬停显示词条/槽数
6-7. 宝石/锁图标改为静态缓存，修复换部件后图标丢失
9. 移速 3.5→4.2（1.2 倍），加速度 40、减速度 55
10. 移除武器架，三把武器直接等距摆放
11. 练习木桩只在 -autotest 下生成
12. 死亡回初始房（销毁当前层）
13. 金币 /3；部件/宝石掉落率与数量各减半
14. HUD 回血只显示充能 0/10
15. 初始房传送点后方围墙封死
17. 武器以“末”部件中心为轴跟随鼠标；挥砍扫扇形、突刺前后位移
18. 怪物预警改为两条红线 + 中间红色滤镜，0.5 秒后消失
- 场景整体提亮（地板/墙体颜色、相机背景、全局光 1.15）

### 尚未处理（下一轮专项）

- 16：全局 UI 的美术翻新（需先把 IMGUI 迁到 uGUI + TMP）
- 18b：无法找到或不适用的素材清单，交给作者自绘

## 反馈修正 v1.3 — 第 8 条美术替换（2026-12-12）

用户反馈第 8 条（32×32 地面/墙体/角/四种小怪美术替换）完成。素材采用 **DCSS（Dungeon Crawl Stone Soup）CC0 图块集**。

### 接入方式

- 素材放在 `Resources/Art/Tiles/`（floor_0..3、wall_0..3、corner）与 `Resources/Art/Enemies/`（enemy_0..3），
  由已有的 `Editor/PixelArtImporter.cs` 统一套 PPU 32 / Point / 无压缩 / FullRect。
- `PixelArt.cs` 新增 `LoadArt()`：**先查 Resources 真实素材，缺失则回退原程序化占位图**，
  所以删掉素材也不会崩，换美术只改 PNG 不用动调用点。
- `FloorTile(int variant)` / `WallTile(int variant)` 支持 4 变体；房间按 `room.Id`、墙段按名字哈希、
  通道按 `A*2+B` 稳定取变体，避免整层地面完全重复。
- 新增 `CornerTile()` 与 `LevelBuilder.CreateCorner()`：每个房间 + 初始大厅补 4 个墙角块（sortingOrder -49）。

### 亮度问题与处理（重要）

DCSS 地砖本身很暗（`rect_gray` 平均亮度 ~20/255），直接接入实测让地面渲染亮度从 56 掉到 13，
与 v1.2 已做的"场景整体提亮"相冲突。单纯线性放大又会把砖缝高光拉爆。最终用**仿射色阶映射**（`out=a*in+b`）
抬黑位压高光，把典型亮度对齐 v1.2 原位图：地面 ≈48–62（v1.2 为 56）、墙体 ≈80–92（v1.2 为 85），带轻微蓝偏。
校色由 `Tools/build_tiles_from_dcss.py` 完成，可重复执行；原始 DCSS 图块留在 `Tools/dcss_source/`。

### 素材与许可

- 来源 `https://github.com/crawl/tiles`（`releases/Nov-2015/`），许可 **CC0 1.0**，不要求署名。
- 出处、逐文件对应表、改动说明：`Assets/_Project/Art/DCSS_TILESET_LICENSE.md`。
- 墙角 `corner.png` 为派生图：DCSS 用整块墙贴图、**没有墙角自动拼接图块**，故以 `wall_2` 做描边+倒角派生。

### v1.3 验证

| 项 | 结果 |
|---|---|
| 构建 | ✅ `BuildResult=Succeeded errors=0`（105,145,713 bytes） |
| 冒烟 | ✅ `-autotest` 24 张截图全部通过，流程与 v1.2 一致 |
| 地面/墙体 | ✅ 4 变体生效，房间之间有纹理差异 |
| 墙角 | ✅ 房间与初始大厅四角均有墙角块，墙体碰撞未变 |
| 四种小怪 | ✅ 近战/持盾/投弹/弓箭轮廓与配色区分明确 |
| 亮度回归 | ✅ 地面实测亮度 48–62，与 v1.2 的 56 基本持平，未出现变暗 |

### v1.3 已知遗留

- **主角仍是程序化占位图**，与 DCSS 小怪精度差距明显，是目前最扎眼的视觉短板（第 5.3 节清单第 2 项）。
- Boss、传送门、宝箱、篝火、宝石、锁、武器图标、特效仍是程序化占位。
- 地面变体是"整块矩形一个变体"，不是逐格随机；走廊地面同理。
- 房间暖色/主题化（不同层不同砖色）未做。

### 尚未处理（v1.3 之后）

- 18b：无法找到或不适用的素材清单，交给作者自绘

## 反馈修正 v1.4 — 第 16 条 UI 翻新（2026-12-12）

第 16 条（全局像素 UI 翻新）完成：**IMGUI 全部迁到 uGUI + TextMeshPro**，全项目 `OnGUI` 归零。

### 为什么必须先迁移

IMGUI 的 `OnGUI` 画出来的东西不在 UI 层级里，Pipeline / 编辑器读不到，也没法做成套的九宫格皮肤。
迁移方向定为 **uGUI + TMP**（`com.unity.ugui 2.0.0` 已装，含 TMP，无需额外装包）。

### 前置资源（踩过的坑，重要）

1. **TMP Essential Resources 必须手动解包。**
   `AssetDatabase.ImportPackage(..., interactive:false)` 在 batchmode 下**不报错但不落盘**，
   所以用 `Tools/import_tmp_essentials.py` 直接解 `.unitypackage`（tar.gz + GUID 目录结构）。
2. **像素字体资产要用 `RASTER_HINTED`，不能用 `RASTER`。**
   ark12 是 12px 像素字体，靠 hinting 把笔画对齐整数像素；无 hinting 的 RASTER 会把 1px 细笔画
   抗锯齿掉，实测「攻 / 防 / 充」等字直接缺笔。
3. **字体资产的图集与材质必须在 `CreateAsset` 之后 `AddObjectToAsset`。**
   顺序反了子资产会丢，运行时 TMP 加载字体直接 NRE（表现为所有文字都不显示）。

### 基础层

| 文件 | 作用 |
|---|---|
| `UI/UIRoot.cs` | Overlay Canvas + `ConstantPixelSize`，缩放因子取 `round(屏高/360)` 的整数；设计分辨率 **640×360**，与 Pixel Perfect Camera 网格对齐。另负责补 EventSystem |
| `UI/UISprites.cs` | 程式化像素皮肤：面板/格子/按钮九宫格 + 选中框 + 纯白块，PPU=1（1 贴图像素 = 1 Canvas 单位） |
| `UI/UIBuilder.cs` | RectTransform 摆放、文字、进度条、按钮的统一构建入口 |
| `UI/UiClickTarget.cs` | 指针事件桥，把左键/右键/悬停转成回调 |
| `UI/UIFont.cs` | 只保留 TMP 字体资产入口（IMGUI 的 GUIStyle 辅助已删） |
| `Editor/UiAssetBuilder.cs` | 导入 TMP 资源 + 烘焙 `Resources/UI/ArkPixel12.asset` |

### 已迁移界面（7 个文件全部）

`HudDebug`（局内 HUD）、`MenuUI`（主菜单/暂停/设置/角色面板）、`InventoryUI`（背包 + 右键菜单 + 悬停提示）、
`ShopDialogUI`、`VictoryDialogUI`、`MinimapUI`（小地图 + 大地图，改为池化重建而非每帧重画）、`LoadingScreen`。

**所有界面都保持了原有的公开 API**，`GameBootstrap` / `AutoTestRunner` 一行没改。

### 字号规则（关键约定）

像素字体最锐利的字号是 **12 Canvas 单位 = 1080p 下 36px**，字号只能取 12 的整数倍。
- v1.2 的「条内 14px」不是 12 的倍数，本来就是糊的，正是「颗粒不一致」的来源之一
- 排版尺寸可任取整数单位（1 单位 = 1080p 下 3px），只有**字号**受 12 的倍数约束

### v1.4 验证

| 项 | 结果 |
|---|---|
| 构建 | ✅ `BuildResult=Succeeded errors=0` |
| `-autotest` | ✅ 24 张截图全通过，Player.log 异常 0 |
| `-menutest` | ✅ 主菜单正常 |
| `-uitest` | ✅ 暂停 / 设置 / 角色面板 / 存档 4 张正常 |
| `-loadingtest` | ✅ 白屏 + 进度条 + 「加载中…」正常 |
| 残留 IMGUI | ✅ 全项目 `OnGUI` 计数 0 |

### v1.4 已知遗留

- **主角仍是程序化占位图**（第 5.3 节清单第 2 项），与小怪精度差距明显，是当前最扎眼的视觉短板。
- Boss / 传送门 / 宝箱 / 篝火 / 宝石 / 锁 / 武器图标 / 特效仍是程序化占位。
- 背包的雾化背景改成半透明深色遮罩（uGUI 下做毛玻璃成本高，观感接近）。
- 小地图符号仍是字母 S/E/M/C/B（沿用原简化）。
- 验收文档仍是 v1.0，未更新到 v1.4。

## 反馈修正 v1.5 — 第三轮 11 条（2026-12-12）

1. **移速** 4.2 → 5.0
2. **普攻三段连招**：点一次出一段，0.5s 窗口内再点出下一段，超时回第一段（原来是一次点击自动连打三下）
3. **HUD 三条等长**（150 → 90 单位 ≈60%），条内只显示数字，去掉中文；空条改用格子框做底
4. **修复生命加成不生效**：部件/宝石的 `BonusHealth` 原来只在 `SetWeapon` 时写一次 `Health`，
   之后 `InventoryModel.Recalculate()` 没人通知。改为 `PlayerCombat` 每帧同步上限，
   且在 `timeScale=0`（背包打开）时也执行；上限提高时同步补当前血量。
5. **字体**：排查了 RASTER_HINTED / RASTER / SDFAA 三种烘焙 + extraPadding + 负 margin。
   RASTER（无 hinting）会把字形横向切片，SDFAA 糊掉像素硬边，extraPadding 在位图字体上同样切片 →
   **保留 RASTER_HINTED、不开 extraPadding**，血条高度调到 16 避免夹字。用户报的“底部被切”我未能在截图中复现，留待复验。
6. **右键点按重击**：0.3s 术中动作 + 0.3s 后摇（后摇期间不能再次出手）
7. **蓄力**：0.5s 起蓄、1.5s 蓄满
8. **闪避**：翻滚只转人物 `Body` 子节点，武器不跟随
9. **Unity Hub**：`F:\U Project\Kitbash` 已写入 Unity Hub 的 `projects-v1.json`（原文件已备份）；
   GitHub 已推送；GitHub Desktop 需手动 Add local repository（GUI 无法脚本化）
10. **地图逐格铺砖**：废弃 `SpriteDrawMode.Tiled` 拉伸，改为每格一个 SpriteRenderer（格心 x+0.5）；
    房间宽高改偶数、通道宽固定 6，保证四边与门洞对齐；修 `BuildWallCol` 把竖墙当横排的 bug（左侧墙缺失）
11. **背包去雾化**：删掉遮罩层

**v1.5 验证**：构建 errors=0；-autotest 24 张通过；Player.log 异常 0；MapValidation 900 层 0 失败

**v1.5 遗留**：地图逐格铺砖后单层 GameObject 数量上升（约 2000+），如需优化可换 Tilemap；
主角仍为程序化占位图。

## v1.6 — 主角替换（2026-12-12）

- 主角从程序化方块人换成 **DCSS CC0 的 `mon/human.png`**（褐背心 + 蓝裤 + 金发），与小怪风格统一，
  且配色和四种小怪（红/钢/蓝紫/绿）都不撞。
- 4 帧踏步由 `Tools/build_tiles_from_dcss.py` 从单帧派生：上半身下沉 1px + 腿部左右错开 1px，
  输出 `Resources/Art/Player/player_0..3.png`（0/2 站立、1/3 踏步）。
  原始图墨迹顶到 y=0、底到 y=31，整张上下位移会裁掉头发或脚，所以没有采用整体浮动。
- `PixelArt.PlayerFront(frame)` 改为先加载真实素材，缺失时回退原程序化方块人。
- 许可与派生说明已更新到 `Assets/_Project/Art/DCSS_TILESET_LICENSE.md`。

**v1.6 验证**：构建 errors=0；-autotest 24 张通过；Player.log 异常 0

**仍未替换（程序化占位）**：Boss、传送门、宝箱、篝火/商人、宝石、锁、武器图标、特效。

## v1.7 — Boss 替换（2026-12-12）

- Boss 从程序化红色恶魔换成 **DCSS CC0 的 `mon/unique/cerebov.png`**。
- 原图 32×48，在 PPU 32 下只有 1×1.5 单位（比原来 2×2 的 Boss 还小），
  所以用最近邻 **2 倍整数放大到 64×96**（渲染为 2×3 单位），像素整块放大、不糊也不重绘。
- 产出 `Resources/Art/Boss/boss.png`；`PixelArt.BossSpriteBig()` 改为先加载真实素材，缺失回退原程序化占位。
- 注意：Boss 图块在 DCSS 的 `mon/unique/` 子目录里，不是 `mon/` 根目录。

**v1.7 验证**：构建 errors=0；-autotest 24 张通过；Player.log 异常 0
（顺带确认反馈 #4：实机截图里生命显示 65/70，装备带来的上限加成已生效）

**仍未替换（程序化占位）**：传送门、宝箱、篝火/商人、宝石、锁、武器图标、特效。

## v1.8 — 自绘素材接入位（2026-12-12）

用户选择「自绘」剩余道具（交接文档 5.3 清单），所以这一版把**代码侧接入点先铺好**，
画好的 PNG 按文件名丢进目录即可生效，不需要改代码。

- `PixelArt` 的 `PortalSprite / ChestSprite / CampfireSprite / PedestalSprite / DummySprite / LockSprite / GemSprite`
  都改成「先 `LoadArt` 取真实素材，缺失回退程序化占位」。
- 预留目录：`Resources/Art/Props/`、`Resources/Art/Gems/`、`Resources/Art/UI/`。
- 缺素材时会在 Player.log 打一次提示（每个文件一条），可以当待办清单看；素材到位后自动消失。
- 详细规格（文件名 / 尺寸 / 编号对应关系 / 配色建议）：
  `demo策划文件/Kitbash_自绘素材需求_v1.8.md`

**v1.8 验证**：构建 errors=0；-autotest 24 张通过；Player.log 异常 0（仅 14 条缺素材提示）

**待用户自绘**：portal 16²、chest/chest_open 32²、campfire 32²、pedestal 16²、dummy 32²、
gem_0..7 各 16²、lock 12²。

## v1.9 — 打开工程自动进入 Main 场景（2026-12-12）

**问题**：从 Unity Hub 打开工程时，编辑器停在空白 Untitled 场景，看起来像"工程是空的"。
原因是 `Library/` 被 `.gitignore` 排除，新克隆的环境没有「上次打开的场景」记录
（`Library/LastSceneManagerSetup.txt` 内容为 `sceneSetups: []`）；
而本工程是**纯代码驱动**——`Main.unity` 里只有一个 `Bootstrap`，玩家/地图/UI 全由 `GameBootstrap` 运行时生成，
所以即使打开了场景，不按 Play 也只有一个空物体。

**修复**：新增 `Scripts/Editor/AutoOpenMainScene.cs`（`[InitializeOnLoad]`）——
编辑器空闲时若当前是空白 Untitled 场景（未被修改、根物体 ≤2），自动打开 `Main.unity`。
批处理构建/播放模式下不插手。

**验证**：batchmode 自检 `-executeMethod Kitbash.EditorTools.AutoOpenMainScene.SelfCheck` → **PASS**
（空白场景判定为 true、已打开真实场景后判定为 false、实际打开后路径为 `Assets/_Project/Scenes/Main.unity`）

## v1.10 — 修复初始房进不去传送门（2026-12-12）

**现象**：初始房（大厅）往右走无法进入侧厅，传送门拿不到。

**根因**：v1.5 重写大厅时门洞位置写错。
- 大厅右墙在 `x=-95`，门洞被写成 `doorCenter = yMax-1 = 3` → 开口落在 `y=2..4`
- 但侧厅只覆盖 `y=-2..1`，且侧厅**顶墙正好在 `y=2`** → 门洞被堵死，侧厅与传送门完全封闭
- 修法：门洞的宽度与中心直接取侧厅几何（宽 = 侧厅高 4，中心 = 侧厅竖直中心 0），不再写魔数

**中途踩的坑**：`BuildWallCol` 的签名是 `(doorWidth, doorCenter)`，第一次修复把两个参数传反了，
`doorWidth` 变成 0 → 等于没开门洞。**这是新加的 `LobbyPathValidation` 自动查出来的**，否则又要靠试玩才发现。

**新增校验**：`Scripts/Editor/LobbyPathValidation.cs`
用玩家真实碰撞半径（0.28）沿「大厅中心 → 传送门」每 0.1 单位做圆重叠采样，并单独检查门洞位置是否通畅。
以后这类「房间/门洞对不齐」的问题可以自动抓出来。

**验证**：
- `-executeMethod Kitbash.EditorTools.LobbyPathValidation.Run` → **PASS**（路径畅通、门洞通畅）
- 构建 `errors=0`
- `-autotest` 24 张通过（autotest 本身就要从大厅走进传送门进地牢，端到端验证了连通性）
- Player.log 异常 0

## v1.11 — 第四轮 9 条反馈（2026-12-12）

| # | 内容 | 做法 |
|---|---|---|
| 1 | 出生点武器架用 16×16 真素材 | 每把武器按「首/中/后/末」四段装配（与局内手持同一套 offsets），不再用程序化图标 |
| 2 | 第三层不设出口房 | `MapGenerator` 第三层跳过出口选择（`ExitId = -1`）；`LevelBuilder` 无出口时不生成传送门；`Validate`/`MapValidation` 相应放宽 |
| 3 | 换装备后局内武器外观不更新 | `WeaponRuntime` 增加 `Version`，每次 `Recalculate` 自增；`WeaponView` 每帧比对版本并重刷四段贴图 |
| 4 | 武器旋转时轻微形变 | 挂点从 0.55 改到 18/32=0.5625（落在整数像素）；四段间距从 0.5 收到 15/32，让部件重叠 1px 消除接缝。**任意角度旋转产生的锯齿是像素画固有，无法彻底消除** |
| 5 | 普攻判定比视觉小 | 判定半径改为按武器贴图长度推导：四段 2.0 + 挂点 0.55 ≈ 2.55，普攻取 2.6、重击取 3.0 |
| 6 | 圣剑技能特效太小 | `CombatVisuals.HolySword` 整体放大 5 倍 |
| 7 | 蓄力重击改月牙剑气 | 新增 `CrescentWave`：向鼠标方向飞行（16 单位/秒），沿途每个敌人各结算一次伤害，射程 160 像素（=5 单位，`PlayerCombat.CrescentRangePixels`） |
| 8 | 主角碰撞体积 | `CircleCollider2D` 半径 0.28 → 0.224（80%） |
| 9 | 怪物受击反馈 | 受击闪白：`Hurt` 的 flashColor 改为 (3,3,3)（颜色乘法提亮成白闪，原来是暗红看不出）；击退：新增 `CombatTarget.ApplyKnockback`，距离 6/32 单位（`PlayerCombat.KnockbackDistance`） |

**过程中修掉的自身 bug**：`LevelBuilder.Build` 里 `Portal = portal.transform` 在没有出口的第三层会空引用，
导致 autotest 卡死在第 21 张。已改为 `Portal = portal`。

**v1.11 验证**：构建 errors=0；`MapValidation` 900 层 0 失败；`-autotest` 24 张通过；Player.log 异常 0

**未在自动化中覆盖、需实机确认**：月牙剑气的手感与射程、闪白与击退的实际观感。
