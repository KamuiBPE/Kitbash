# 音效来源与许可

本目录的音效来自 Kenney 官方素材站与 OpenGameArt 的公开音效包：绝大多数为 **CC0 1.0（公有领域贡献）**；
其中 `flesh_hit` 使用了 OGA-BY 3.0 的 Fleshy Fight Sounds，`katana_iai` 使用了 OGA-BY 4.0 的 Sword Swing。
第四轮 `holy_sword_land` 曾使用 leohpaz 的 CC-BY 4.0 圣骑士增益层，第十轮重制已**完全移除**该乐声层与天堂和声垫，
现文件仅由 CC0 素材派生；历史署名保留在本文件中。所有作者署名与来源见下表；
其余重制素材均为 CC0 或其派生混音。原始压缩包与试选文件保存在工作区
`output/audio_source/`，不在 Unity 工程的运行资源目录内。

| 游戏内文件 | 原始素材 | 作者 / 来源 | 许可 | 处理 |
|---|---|---|---|---|
| `ui_click.ogg` | Impact Sounds → `impactWood_light_002.ogg` + 51 UI sounds → `click3.wav` | Kenney，https://kenney.nl/assets/impact-sounds 、https://opengameart.org/content/51-ui-sound-effects-buttons-switches-and-clicks | CC0 1.0 | 短木击底 + 有机点击瞬态，截为约 0.12 秒并提升响度；按钮与背包格子咔哒声 |
| `weapon_swing.ogg` | Swishes Sound Pack → `swish-9.wav` + `swish-7.wav` | artisticdude，https://opengameart.org/content/swishes-sound-pack | CC0 1.0 | 降调、叠层、低通与短混响；更沉闷的挥棒/破空感，四把武器普攻与重击共用 |
| `flesh_hit.ogg` | Fleshy Fight Sounds → `sword-1a.wav`（无甲剑砍）+ Squish Sounds Effects → `squish_06.mp3` + Impact Sounds → `impactPunch_medium_000.ogg` | will_leamon，https://opengameart.org/content/fleshy-fight-sounds （OGA-BY 3.0）；EZduzziteh，https://opengameart.org/content/squish-sounds-effects （CC0）；Kenney（CC0） | OGA-BY 3.0 + CC0 1.0 | 将无甲血肉剑砍降调，与湿软挤压声、低频重击叠合并限幅；更沉、带爆汁溅血感 |
| `buff_q.ogg` | Magic Words + Healing Sound Effect → `health_restore.wav`（竖琴治疗）+ Heavenly Loop → `Heavenly Loop_0.ogg`（柔和天堂和声垫） | Spring Spring，https://opengameart.org/content/magic-words-healing-sound-effect （CC0）；isaiah658，https://opengameart.org/content/heavenly-loop （CC0） | CC0 1.0 | 第四轮彻底替换：暖色竖琴治疗音渐起，下垫低亮度的天使感环境和弦，经自制的指数衰减立体声厅堂脉冲响应做卷积混响，低通去尖、缓入缓出；不再使用旧治愈合成音。四把 Q 与圣枪形态开启共用。第八轮：只保留前半段上扬（0–1.05 秒），0.86 秒起 0.19 秒淡出，把后面约 2.35 秒的余韵/混响尾全部切掉，收尾干脆 |
| `holy_sword_land.ogg` | `sword_clash.1.ogg`、`sword_clash.8.ogg`（降调）+ Impact Sounds → `impactPlate_heavy_000/001/002.ogg`、`impactMetal_heavy_001.ogg`、`impactMetal_medium_000.ogg`、`impactPunch_heavy_000.ogg`、`impactMining_000.ogg` + `bfh1_rock_hit_01.ogg`、`bfh1_rock_breaking_02.ogg`、`bfh1_rock_breaking_03.ogg` | StarNinjas，https://opengameart.org/content/20-sword-sound-effects-attacks-and-clashes （CC0）+ Kenney，https://kenney.nl/assets/impact-sounds （CC0）+ rubberduck，https://opengameart.org/content/75-cc0-breaking-falling-hit-sfx （CC0） | CC0 1.0 | 第四轮曾为金属撞击+岩石层叠圣骑士增益和弦与天堂和声垫；**第十轮彻底去掉全部乐声层**，重制为纯效果音：降调的金属刀剑撞击 + 厚金属板/金属件震动 + 低频重物底 + 岩石撞击碎裂层，经自制短立体声厅堂卷积混响得到一点金属震动余音；收敛高频去尖。全长 1.30 秒（≤1.5 秒），末尾淡出。 |
| `guard_perfect.ogg` | `sword_clash.5.ogg` | StarNinjas，https://opengameart.org/content/20-sword-sound-effects-attacks-and-clashes | CC0 1.0 | 原样复制；完美格挡清脆金属声 |
| `guard_dull.ogg` | Impact Sounds → `impactPunch_medium_000.ogg` + `sword_clash.10.ogg` 降调 | Kenney + StarNinjas | CC0 1.0 | 低频金属声降调后与闷击混合、截短淡出；普通格挡 |
| `spear_thrust.wav` | Swishes Sound Pack → `swish-11.wav` | artisticdude，https://opengameart.org/content/swishes-sound-pack | CC0 1.0 | 原样复制；长枪突刺的气流声 |
| `axe_e_crack.ogg` | Earthquake and Open sesame → `shake.flac` + Impact Sounds → `impactPunch_heavy_000.ogg` + `bfh1_rock_breaking_01/02/03.ogg`、`bfh1_rock_hit_01.ogg` | mieki256，https://opengameart.org/content/earthquake-and-open-sesame （CC0）+ Kenney（CC0）+ rubberduck，https://opengameart.org/content/75-cc0-breaking-falling-hit-sfx （CC0） | CC0 1.0 | 第六轮重制：减少闷隆隆占比，三层岩石崩裂+岩石撞击瞬态提前并提高中高频；峰值压缩后整体更响更脆，像重拳打爆山石。第十轮：只保留前半段裂地（0–0.98 秒），0.82 秒起 0.16 秒淡出，后段约 0.87 秒的低频余韵/拖尾全部切掉，收尾干脆 |
| `katana_iai.ogg` | Sword Swing → `sword_sfx.wav` + 20 Sword Sound Effects → `sword.4.ogg` | DavidW，https://opengameart.org/content/sword-swing （OGA-BY 4.0）；StarNinjas，https://opengameart.org/content/20-sword-sound-effects-attacks-and-clashes （CC0） | OGA-BY 4.0 + CC0 1.0 | 将游戏化金属挥剑与高频锐利破空层叠，加入短混响尾、提升响度；延长为更有力的太刀拔刀斩，一闪与 E 四刀共用 |
| `dodge_wind.wav` | Swishes Sound Pack → `swish-9.wav` | artisticdude，https://opengameart.org/content/swishes-sound-pack | CC0 1.0 | 原样复制；闪避时迎风掠过 |
| `footstep_0.ogg` … `footstep_4.ogg` | RPG Audio → `footstep08.ogg`（变体0/1，略不同音高）、`footstep01.ogg`、`footstep00.ogg`、`footstep03.ogg` 的**第一次硬鞋底接触段** | Kenney，https://kenney.nl/assets/rpg-audio | CC0 1.0 | 第十三轮：回到最纯粹的单次真实脚步。每个变体只用一段鞋底脚步录音里脚跟落地的第一下硬接触（约 0.08～0.17 秒），切掉脚跟到脚尖的软过渡/摩擦尾音，不再叠加木板敲击、不合成噪声、不做压缩饱和与混响；仅轻量高通约 110Hz 去掉中空低频、轻提 1.8k/5.5k 让落地更硬更脆，短淡出后按等响度做纯线性增益；峰值≤0.95。`Sfx.PlayFootstep` 基量：第十四轮 1.0 → 0.5（小一半）；第十五轮再减小四分之一 → 0.375（素材本身未改） |
| `goblin_0.wav` … `goblin_3.wav` | Goblins Sound Pack → `goblin-4.wav`、`goblin-9.wav`、`goblin-12.wav`、`goblin-3.wav` | artisticdude，https://opengameart.org/content/goblins-sound-pack | CC0 1.0 | 原样复制；依次对应近战、持盾、投弹、弓箭四种小怪 |
| `boss_roar.ogg` | CC0 Deep Monster Roar → `monster_roar.wav` | trazzz123，https://opengameart.org/content/cc0-deep-monster-roar | CC0 1.0 | 重新编码，入场时降调播放并在 5 秒内渐弱 |
| `boss_growl.ogg` | CC0 Deep Monster Roar → `monster_roar.wav` 中段 0.75–2.25 秒 | trazzz123，https://opengameart.org/content/cc0-deep-monster-roar | CC0 1.0 | 截取、降调、首尾淡入淡出；受击 10% 与死亡低吼 |

CC0 1.0 许可文本：https://creativecommons.org/publicdomain/zero/1.0/
OGA-BY 4.0 许可：https://opengameart.org/content/oga-by-40
OGA-BY 3.0 许可：https://opengameart.org/content/oga-by-30
CC-BY 4.0 许可：https://creativecommons.org/licenses/by/4.0/

说明：`ui_click`、`weapon_swing`、`flesh_hit`、`buff_q`、`holy_sword_land`、`axe_e_crack`、`katana_iai`
均为上述开放素材经过降调/增益/均衡/混响/混音后的派生音效；`guard_dull` 也是 CC0 派生混音。
其中 OGA-BY 署名对象为 **DavidW**（Sword Swing）与 **will_leamon**（Fleshy Fight Sounds）；
第四轮曾加入 CC-BY 署名对象 **leohpaz**（8 Heals and Buffs SFX 的 `16_Atk_buff_04.wav`，曾用于第四轮 `holy_sword_land` 的圣骑士祝福层）；第十轮重制的 `holy_sword_land` 已不再包含该素材。
未使用付费或禁止再分发的素材；其余未在本轮改动的音效来源见上表及前一轮记录。
