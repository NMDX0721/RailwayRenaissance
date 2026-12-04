# 铁路复兴：沙能冲击 — 雾峰 3D 走廊场景 AI 配乐提示词圣经

> 适用场景：`Assets/Scenes/WufengCorridor_V1.unity`（`K-0+120 .. K8+200` 8.32 km 3D 开放走廊）  
> 适用工具：Suno AI v4.5+（Custom Mode，推荐搭配 `instrumental, no vocals`）  
> 声学血统：严格承接 `Assets/Resources/bgm/` 既有核心曲目（`iron_and_ash`、`cloud_rail`、`platform`、`first_light`、`night_cargo`、`wild_tracks`、`wheels_joke`、`borderline`、`sleepers`）

---

## 一、IP 统一声纹圣经（防割裂总纲）

为了避免 3D 开放世界跑图时音乐与既有序章 VN / 平板音乐库产生“换了个游戏”的割裂感，所有雾峰走廊新曲必须锁定以下 **4 条声纹铁律**：

1. **核心原声乐器家族（写实暖调工业 × 日式/东亚铁路怀旧）**
   - **主奏锚点**：温暖立式钢琴（带轻微毛毡/木质机械感）、指弹民谣/尼龙弦吉他、独奏大提琴（担任“第二人声/老一辈铁路人的回忆应答”）。
   - **点缀与地域风味**：轻扫军鼓/毛刷鼓（brushed snare）、立式低音提琴（upright bass）、口琴或柔和圆号（承接 `Sleepers` / `Embers` 的铁路传承感）；茶山与溪谷段加入极克制的竹笛/箫气声或拨弦弦乐，保持浙东山乡与朝鲜/东亚五声音阶的微妙融合（与 `Iron & Ash` 同源）。
   - **禁止元素（Negative Constraints）**：严禁重型 EDM、Trap 808 低频、赛博朋克合成器主音（neon synth lead）、好莱坞预告片铜管齐奏（epic trailer brass）、过度失真电吉他或现代商业流行电鼓。

2. **与 3D 实机音效共存（让位给 NF-5K 柴油机与自然声）**
   - 在 `WufengCorridor_V1` 中，玩家会持续听到 **NF-5K 柴油发电机低频轰鸣、25 米钢轨接头“哐当”声、刹车风缸排气声、步行喘息与 `K5+200` 溪流白沫声**。
   - 因此所有 3D 巡航与探索 BGM 必须**主动让出 60–180 Hz 重低频与高频嘶声**，避免使用密集底鼓或高频镲片碎片，保持中频温暖透明、编曲留白充足。

3. **长时段无缝循环与低听觉疲劳**
   - 开放走廊单次漫游/行车可达 10–30 分钟，曲目必须走 **3:30–4:30 渐进循环架构**：由稀疏独奏起手 → 中段温和展开 → 尾声自然收束回开头同款单乐器与同调和弦，避免情绪大起大落的“剧场式高潮”导致反复循环时出戏。

4. **天时与尺度联动（对应 `CorridorAtmosphereController` 与 `WufengCorridorTrainBridge`）**
   - 白昼晨光（`07:00–11:30`）→ 暖阳巡航（`11:30–17:00`）→ 樱花粉暮站灯（`17:00–19:30`）→ 地沟夜巡（`20:00–05:00`）→ 特殊触发（`K5+200` 溪谷巡线 / `0.20 m` 五鼠尺度 / 欠超高超速警报），每首曲子均围绕同一套主旋律动机（`C / G / A / E` 邻近调性家族）做配器与速度变奏。

---

## 二、雾峰走廊 3D 场景 BGM 全矩阵（8 首）

> 使用方法：在 Suno Custom Mode 中打开 **Instrumental**（或同时在 Style 中保留 `instrumental, no vocals`），将 **Style**（均已控制在 750–920 字符内）直接复制到 Style 框，将 **Lyrics（纯音乐结构标签）** 复制到 Lyrics 框以精确控制呼吸感与循环头尾。

---

### 1. `wf_station_morning`《雾峰晨露》（雾峰站晨间 & 站台漫游）

- **触发场景**：`07:00–11:30` 雾峰村站（`K0+000`）下车、站台樱花树下待机、老陈地沟检修棚晨间整备。
- **IP 血统**：`first_light.mp3`（晨光）+ `platform.mp3`（站台）的 3D 实景延续。
- **调性与速度**：`74 BPM · C Major`（自然明朗、略带老站台怀旧感）。

**Suno Style（可直接复制）**
```text
Warm acoustic indie folk and chamber ambient, felt upright piano and gentle fingerpicking acoustic guitar carrying a nostalgic East Asian pentatonic-tinged melody, soft solo cello entering as a warm second voice, subtle upright bass, light brushed snare only in middle section, delicate morning air atmosphere with warm tape saturation and natural wooden room reverb, sparse breathing intro resolving back to solo felt piano and guitar harmonics for seamless looping, evocative of dew on old railway sleepers and cherry blossoms at a quiet countryside station, instrumental, no vocals, 74 BPM, key of C major, no synth leads, no heavy drums, no sub bass, no epic brass, no electronic beats, no dark horror elements
```

**Suno Lyrics（结构控制）**
```text
[Intro]
(felt upright piano, soft morning chords, wide air)

[Theme A]
(fingerpicking acoustic guitar enters gently, unhurried melody)

[Theme B]
(solo cello answers softly, warm upright bass underneath)

[Interlude]
(light brushed percussion whispers like a distant breeze, delicate piano arpeggios)

[Theme A Reprise]
(full warm acoustic ensemble, gentle and grounded, sunlit station bench feeling)

[Outro]
(gradually strips back to felt piano and single guitar harmonics, fading cleanly for seamless loop)
```

---

### 2. `wf_corridor_cruise`《轨缝上的春风》（8.32 km NF-5K 驾驶 & 油菜花海巡航）

- **触发场景**：驾驶 NF-5K 列车穿行 `K0+185` 道口、油菜花田与浙东山谷，或沿线 3D 远景巡航。
- **IP 血统**：`cloud_rail.mp3`（云轨）的地面铁道化变体；用轻柔规律的吉他拨弦与刷鼓脉冲暗合 **25 米钢轨接头的“哐当-哐当”韵律**。
- **调性与速度**：`86 BPM · G Major`（与主题歌《Sleepers》同调，车轮滚滚向前的希望感）。

**Suno Style（可直接复制）**
```text
Spacious acoustic folk road-trip theme, open-G tuning acoustic guitar fingerpicking and warm pedal steel swells carrying a hopeful melody, soft felt piano chords, subtle muted harmonica phrase in the bridge, steady light brushed train-like shuffle groove on snare and shaker mimicking gentle rail joints without heavy kick drum, warm upright bass, bright spring valley sunlight atmosphere, vintage analog tape warmth, clean midrange leaving low-end space for diesel engine ambience, instrumental, no vocals, 86 BPM, key of G major, no EDM, no synth bass, no heavy rock drums, no trailer brass, no aggressive distortion
```

**Suno Lyrics（结构控制）**
```text
[Intro]
(open acoustic guitar fingerpicking, gentle train-like pulse)

[Section A]
(warm upright bass and light brushed snare join, steady forward motion)

[Section B]
(pedal steel guitar swells softly like wind over yellow canola fields, felt piano adds sparkle)

[Bridge]
(brief warm harmonica countermelody, nostalgic and open-sky feeling)

[Section A Reprise]
(relaxed rolling groove, hopeful sunlit countryside rhythm)

[Outro]
(reduces back to solo open-G acoustic guitar pulse, clean loopable ending)
```

---

### 3. `wf_gully_patrol`《溪谷与道尺》（K2+100 急弯 & K5+200 涵洞溪流巡线）

- **触发场景**：徒步巡检 `K2+100` 欠超高路堑、`K3+500` 渗水冲沟、`K5+200` 水泥箱涵与山涧溪流、道班房周边。
- **IP 血统**：`wild_tracks.mp3`（野轨）+ `iron_and_ash.mp3`（铁与灰）的写实工务巡线版。
- **调性与速度**：`64 BPM · A Minor / C Major`（冷静、专注、带着山涧水汽与工务传承的厚重）。

**Suno Style（可直接复制）**
```text
Minimalist atmospheric acoustic and chamber ambient, sparse nylon-string guitar notes, warm resonant solo cello bowing long thoughtful lines, delicate felt piano intervals with wide natural valley reverb, subtle mallet marimba or muted pizzicato pulse like measuring track gauge step by step, organic rustic timber and stone acoustics, calm focused inspection mood with understated melancholy and quiet resilience, designed to blend seamlessly with flowing creek water and wind ambience, instrumental, no vocals, 64 BPM, key of A minor, no drums, no percussion kits, no electronic glitches, no sci-fi synths, no loud swells
```

**Suno Lyrics（结构控制）**
```text
[Intro]
(sparse nylon guitar harmonics, airy mountain valley space)

[Movement 1]
(solo cello enters with slow, grounded melody, felt piano single notes answering)

[Movement 2]
(soft pizzicato strings create a steady walking pace, thoughtful and observant)

[Bridge]
(warm sustained cello harmonic, quiet reflection by the stone culvert)

[Outro]
(pizzicato fades out, leaving sparse guitar and soft piano tail for seamless loop)
```

---

### 4. `wf_chashan_terrace`《茶山午后》（K8+000 茶山站 & 层叠茶垄）

- **触发场景**：抵达 `雾2 茶山站（K8+000）`、二层砖木站房与水井竹椅院落、层叠茶园坡面漫游。
- **IP 血统**：在 `platform.mp3` 暖意民谣底色上，融入浙东江南茶乡的竹木质感。
- **调性与速度**：`78 BPM · D Major`（阳光晒暖茶青与青瓦的慵懒、惬意、烟火气）。

**Suno Style（可直接复制）**
```text
Cozy East Asian pastoral acoustic folk, warm nylon acoustic guitar fingerpicking, delicate bamboo flute dizi playing a gentle breathy pentatonic phrase, soft pizzicato strings and warm cello harmony, subtle upright bass, light wooden percussion taps like bamboo wind chimes, sunlit afternoon tea terrace atmosphere in southern mountain village, intimate wooden studio reverb, unhurried and deeply comforting, preserving the grounded railway folk IP tone without turning into generic classical Chinese cliché, instrumental, no vocals, 78 BPM, key of D major, no trap beats, no synth pads, no guzheng glissando overload, no heavy drums
```

**Suno Lyrics（结构控制）**
```text
[Intro]
(warm nylon guitar arpeggios, sunlit afternoon breeze)

[Section A]
(delicate breathy bamboo flute enters with a simple four-bar pastoral motif)

[Section B]
(warm cello and pizzicato strings weave beneath, gentle courtyard warmth)

[Interlude]
(guitar and soft wooden percussion only, relaxed tea-garden stillness)

[Section A Reprise]
(flute and guitar duet, peaceful village station atmosphere)

[Outro]
(flute fades early, solo nylon guitar settles on a warm D major chord)
```

---

### 5. `wf_dusk_sakura`《粉暮与站灯》（17:00–19:30 魔幻黄昏 & 站台暖灯点亮）

- **触发场景**：`CorridorAtmosphereController` 进入日落粉紫天穹、站台暖灯（`NightLampFactor`）自动亮起、樱花树影拉长的黄金时刻。
- **IP 血统**：直接变奏自 `iron_and_ash.mp3`（铁与灰）的核心情感动机——全作最具“新海诚式铁路黄昏记忆”的一首。
- **调性与速度**：`68 BPM · E Minor → G Major`（前段微酸涩回忆，中段转暖灯亮起的温柔守望）。

**Suno Style（可直接复制）**
```text
Nostalgic cinematic chamber orchestra, intimate felt piano carrying a bittersweet anime-film melody, lush warm string ensemble swelling gently like golden dusk turning to twilight violet, expressive solo violin and cello duet, subtle French horn warmth in the distance, delicate celesta shimmer mimicking warm station platform lamps turning on at sunset, wide concert hall reverb, heartfelt and poetic without melodrama, echoing the core motif of Iron and Ash, instrumental, no vocals, 68 BPM, key of E minor resolving to G major, no drums, no percussion, no modern synths, no distorted guitars
```

**Suno Lyrics（结构控制）**
```text
[Intro]
(solo felt piano, delicate sunset chords, lingering sustain)

[Theme A]
(solo violin enters softly with a bittersweet nostalgic line)

[Theme B]
(warm strings and distant French horn bloom gently as twilight settles, celesta sparkles softly)

[Climax - Gentle Swell]
(violin and cello intertwine in G major, warm golden-violet emotional glow, restrained and tender)

[Outro]
(strings recede softly, returning to solo felt piano and one held warm note)
```

---

### 6. `wf_night_depot`《地沟守夜人》（20:00–05:00 夜间站场 & 老陈地沟检修棚）

- **触发场景**：夜间驻车、雾峰西侧会让线地沟检修、站房值班室暖灯孤照的深夜探索。
- **IP 血统**：`night_cargo.mp3`（夜行货）的地面站场姐妹曲——寂静、机械余温与守夜人的孤独温柔。
- **调性与速度**：`58 BPM · E Minor`（极缓呼吸感，像深夜拧紧一颗螺栓后听见远处虫鸣）。

**Suno Style（可直接复制）**
```text
Slow nocturnal ambient piano and cello, sparse low-register upright piano chords with audible pedal resonance, deep soulful solo cello countermelody moving slowly in the dark, faint warm analog tape hiss and subtle brushed metallic shimmer like cooling steel rails at midnight, vast quiet night air reverb, deeply intimate and grounded, sibling piece to Night Cargo, leaving plenty of silence between phrases, instrumental, no vocals, 58 BPM, key of E minor, no drums, no heavy bass drops, no horror dissonances, no sci-fi synths, no bright pop elements
```

**Suno Lyrics（结构控制）**
```text
[Intro]
(deep quiet space, two slow upright piano chords with long decay)

[Verse]
(solo cello enters low and warm, unhurried nocturnal dialogue)

[Interlude]
(piano only, sparse high-register notes like a single inspection pit lamp)

[Reprise]
(cello returns gently, quiet warmth beneath the cold night sky)

[Outro]
(gradually fades into sparse piano resonance and calm midnight silence)
```

---

### 7. `wf_mouse_scale`《二十厘米的站台》（`M` 键五鼠 0.20 m 尺度探索）

- **触发场景**：按下 `M` 键切换至 `0.20 m` 五鼠微小视角，在道砟石缝、野花茎叶与站台盲道砖之间穿行。
- **IP 血统**：`wheels_joke.mp3`（方向盘在笑）的精致室内乐姐妹篇——把“搞笑滑稽”收敛为“奇趣、灵动、微缩童话工业感”，避免喧宾夺主。
- **调性与速度**：`102 BPM · F Major`（轻巧跳音，不吵闹）。

**Suno Style（可直接复制）**
```text
Whimsical light chamber folk, bouncy pizzicato strings and playful acoustic guitar fingerpicking, delicate music box and wooden marimba accents, soft clarinet trading curious little phrases like tiny paws scurrying between railway ballast stones and wildflower stems, light shaker and soft woodblock ticks, charming miniature perspective atmosphere, warm natural wooden room acoustics, quirky yet cozy and refined, sibling piece to The Wheel's Joke without cartoon sound effects, instrumental, no vocals, 102 BPM, key of F major, no brass blasts, no EDM, no heavy drums, no harsh high-pitched synths
```

**Suno Lyrics（结构控制）**
```text
[Intro]
(delicate music box and pizzicato bass tiptoeing gently)

[Section A]
(playful acoustic guitar and clarinet hop through a curious melody)

[Section B]
(wooden marimba joins with light woodblock ticks, bustling miniature adventure feel)

[Bridge]
(brief hesitant pause, soft curious pizzicato question-and-answer)

[Section A Reprise]
(cheerful light chamber bounce, warm and endearing)

[Outro]
(clean playful descending pizzicato run to a soft final pluck)
```

---

### 8. `wf_sand_alert`《欠超高与暗涌》（超速倾覆预警 / 沙能渗透 / 突发险情）

- **触发场景**：`K2+100` 急弯欠超高超速预警、道口栏杆紧急制动、或后续沙能异常渗透/铁龙对抗事件叠加。
- **IP 血统**：`borderline.mp3`（国境线）的克制写实延续——不走“热血战斗摇滚”，而是**工业机械紧迫感 + 低音弦乐压迫感**。
- **调性与速度**：`122 BPM · D Minor`（干脆、有心跳与机械齿轨张力）。

**Suno Style（可直接复制）**
```text
Tense industrial chamber suspense, rhythmic ticking muted upright piano ostinato and low staccato cello pulse like a racing heartbeat and railway relay clicks, sustained dark viola tension chords, tight brushed snare and low frame drum building controlled urgency without overwhelming train horn or cab alarms, subtle muted brass accents in the middle, gritty analog tape texture, sibling piece to Borderline, grounded railway thriller tension, instrumental, no vocals, 122 BPM, key of D minor, no dubstep, no cyberpunk synths, no metal guitars, no chaotic noise
```

**Suno Lyrics（结构控制）**
```text
[Intro]
(tight ticking muted piano ostinato, faint low cello tension)

[Build]
(staccato low strings and crisp frame drum pulse enter, rising urgency)

[Tension Peak]
(driving rhythmic ostinato with restrained dark brass stabs, heart-racing railway suspense)

[False Calm]
(sudden drop to ticking piano and high sustained viola harmonic, breath-holding silence)

[Outro]
(pulse returns cleanly for seamless combat/alert loop)
```

---

## 三、Suno 生成与游戏内接入实操清单

1. **推荐生成流程（Suno v4.5+ Custom Mode）**：
   - 先勾选 **Instrumental**，填入 `Style` 与 `Lyrics` 生成首段（约 2–4 分钟）；若头尾不够干净，用 `Extend` 微调结尾回到开头同款单乐器（如 solo felt piano / solo guitar），确保在 Unity `AudioSource.loop = true` 下首尾交叉淡入淡出（Crossfade `1.5s–2.0s`）无明显断层。
2. **响度与频段验收（防止压过列车/自然音效）**：
   - 导出 MP3/OGG 导入 `Assets/Resources/bgm/` 后，建议整体响度控制在 **`-16 LUFS` ~ `-18 LUFS`**（与 `ambient_nature.mp3`、`calm.mp3` 同级），避免 `-10 LUFS` 过响曲目盖住 NF-5K 驾驶室柴油机、制动风声与语音。
3. **建议落盘文件名（与现有 `Assets/Resources/bgm/` 命名规范一致）**：
   - `wf_station_morning.mp3`
   - `wf_corridor_cruise.mp3`
   - `wf_gully_patrol.mp3`
   - `wf_chashan_terrace.mp3`
   - `wf_dusk_sakura.mp3`
   - `wf_night_depot.mp3`
   - `wf_mouse_scale.mp3`
   - `wf_sand_alert.mp3`
