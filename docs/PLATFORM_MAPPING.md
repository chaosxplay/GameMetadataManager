# GMM 统一游戏平台对应表

> 当前基线：main，已合并 PR [#70 — Add unified ES-DE and ScreenScraper platform database](https://github.com/chaosxplay/GameMetadataManager/pull/70)。原开发分支已删除。  
> 本文依据 main 中的 ES-DE 系统目录、GMM canonical 映射及各资料源映射代码整理；平台目录快照包含 195 个系统目录项和 142 个不同的 ES-DE platform tag。修改代码映射时应同步更新本文。

## 当前平台选择器分组

资料刮削页的平台下拉框将已识别平台归入以下八个可本地化家族：Arcade、Nintendo、Sega、Sony、Microsoft、Other Game Consoles、Computers and Computing Platforms、Other and Emerging Platforms。分组仅用于界面浏览，不会改变 ES-DE 原始目录名、platform tag、GMM canonical ID 或各资料源自己的平台 ID。未分类的新系统默认归入 Other Game Consoles。

### 平台家族归类依据

平台选择器的家族分类优先依据**运行所依赖的硬件平台及其所属生态**，而不是只看设备/外设的制造商名称。制造商、ES-DE 显示名称、ROM 目录名、GMM canonical ID 和界面家族是不同维度，不应互相替代。

- **Bandai SuFami Turbo（ES-DE 目录 `sufami`）归入 Nintendo 家族。** SuFami Turbo 是连接 Super Famicom 卡带接口并依托 SFC 硬件运行的专用外设/游戏系统，属于 Super Famicom 生态；Bandai 是制造商，不因此将其归入 Bandai 或 Other 家族。
- 此分类只决定平台选择器中的家族位置。`sufami` 仍保留自己的 ES-DE 目录名、platform tag 和 GMM canonical ID，不与 `sfc` 合并，也不改变资料源平台映射。
- 对其他扩展设备或兼容系统采用同一原则：先确认实际运行硬件和依赖关系，再确定 UI 家族；不得仅凭品牌或制造商名称推断平台归属。

## 1. 字段定义

- **ES-DE 目录名**：ROM 文件夹使用的系统目录名。
- **ES-DE platform tag**：ES-DE 系统配置中的 `platformIds`；同一 tag 可以被多个目录共享。
- **GMM canonical ID**：GMM 内部统一平台键。目录名、平台 tag 和 canonical ID 是不同概念。
- **资料源 ID**：各资料源自己的系统/平台编号，仅在对应资料源内有效。
- **资料源别名**：用于名称匹配的文本，不等同于资料源 ID。

平台归并遵循明确的目录覆盖和 tag 映射规则；不能仅因名称相似就把不同平台归为一类。对于共享 tag，只有唯一归属时才允许作为名称回退匹配。

## 2. 完整 ES-DE 系统目录清单（195 项）

本表列出 ES-DE snapshot 的全部目录、完整名称、原始 platform tag、GMM canonical ID，以及代码中明确配置的 ScreenScraper、TheGamesDB、MobyGames 静态 ID。多个 ID 均按代码原值列出；“—”表示未配置静态 ID，不代表该资料源一定没有该平台。

| ES-DE 目录名 | ES-DE 完整名称 | ES-DE platform tag | GMM canonical ID | ScreenScraper ID | TheGamesDB ID | MobyGames ID |
|---|---|---|---|---|---|---|
| `3do` | 3DO Interactive Multiplayer | `3do` | `3do` | 29 | 25 | 35 |
| `adam` | Coleco Adam | `adam` | `adam` | — | — | — |
| `ags` | Adventure Game Studio Game Engine | `pcwindows` | `windows` | — | — | — |
| `amiga` | Commodore Amiga | `amiga` | `amiga` | — | 4911 | 19 |
| `amiga1200` | Commodore Amiga 1200 | `amiga` | `amiga` | — | 4911 | 19 |
| `amiga600` | Commodore Amiga 600 | `amiga` | `amiga` | — | 4911 | 19 |
| `amigacd32` | Commodore Amiga CD32 | `amigacd32` | `amigacd32` | — | 4947 | 56 |
| `amstradcpc` | Amstrad CPC | `amstradcpc` | `amstradcpc` | — | 4914 | 60 |
| `android` | Google Android | `android` | `android` | — | 4916 | 91 |
| `androidapps` | Android Apps | `android` | `android` | — | 4916 | 91 |
| `androidgames` | Android Games | `android` | `android` | — | 4916 | 91 |
| `apple2` | Apple II | `apple2` | `apple2` | — | — | — |
| `apple2gs` | Apple IIGS | `apple2gs` | `apple2gs` | — | — | — |
| `arcade` | Arcade | `arcade` | `arcade` | 75 | 23 | 143 |
| `arcadia` | Emerson Arcadia 2001 | `arcadia` | `arcadia` | — | — | — |
| `archimedes` | Acorn Archimedes | `archimedes` | `archimedes` | — | — | — |
| `arduboy` | Arduboy Miniature Game System | `arduboy` | `arduboy` | — | — | — |
| `astrocde` | Bally Astrocade | `astrocde` | `astrocde` | — | — | — |
| `atari2600` | Atari 2600 | `atari2600` | `atari2600` | 26 | 22 | 28 |
| `atari5200` | Atari 5200 | `atari5200` | `atari5200` | 40 | 26 | 33 |
| `atari7800` | Atari 7800 ProSystem | `atari7800` | `atari7800` | 41 | 27 | 34 |
| `atari800` | Atari 800 | `atari800` | `atari800` | — | — | — |
| `atarijaguar` | Atari Jaguar | `atarijaguar` | `atarijaguar` | 27 | 28 | 17 |
| `atarijaguarcd` | Atari Jaguar CD | `atarijaguarcd` | `atarijaguarcd` | 171 | 29 | — |
| `atarilynx` | Atari Lynx | `atarilynx` | `atarilynx` | — | 4924 | 18 |
| `atarist` | Atari ST | `atarist` | `atarist` | — | 4937 | 24 |
| `atarixe` | Atari XE | `atarixe` | `atarixe` | — | — | — |
| `atomiswave` | Sammy Corporation Atomiswave | `arcade` | `arcade` | 75 | 23 | 143 |
| `bbcmicro` | Acorn Computers BBC Micro | `bbcmicro` | `bbcmicro` | — | — | — |
| `c64` | Commodore 64 | `c64` | `c64` | — | 40 | 27 |
| `cdimono1` | Philips CD-i | `cdimono1` | `cdimono1` | — | 4917 | 73 |
| `cdtv` | Commodore CDTV | `cdtv` | `cdtv` | — | — | — |
| `chailove` | ChaiLove Game Engine | `love` | `love` | — | — | — |
| `channelf` | Fairchild Channel F | `channelf` | `channelf` | — | — | — |
| `coco` | Tandy Color Computer | `coco` | `coco` | — | — | — |
| `colecovision` | Coleco ColecoVision | `colecovision` | `colecovision` | — | 31 | 29 |
| `consolearcade` | Console Arcade Systems | `arcade` | `arcade` | 75 | 23 | 143 |
| `cps` | Capcom Play System | `arcade` | `arcade` | 75 | 23 | 143 |
| `cps1` | Capcom Play System I | `arcade` | `arcade` | 75 | 23 | 143 |
| `cps2` | Capcom Play System II | `arcade` | `arcade` | 75 | 23 | 143 |
| `cps3` | Capcom Play System III | `arcade` | `arcade` | 75 | 23 | 143 |
| `crvision` | VTech CreatiVision | `crvision` | `crvision` | — | — | — |
| `daphne` | Daphne Arcade LaserDisc Emulator | `daphne`, `arcade` | `daphne` | — | — | — |
| `desktop` | Desktop Applications | `pcwindows` | `windows` | — | — | — |
| `doom` | Doom | `pc`, `pcwindows` | `pc` | — | — | — |
| `dos` | DOS (PC) | `dos` | `dos` | — | — | 2 |
| `dragon32` | Dragon Data Dragon 32 | `dragon32` | `dragon32` | — | — | — |
| `dreamcast` | Sega Dreamcast | `dreamcast` | `dreamcast` | — | 16 | 8 |
| `easyrpg` | EasyRPG Game Engine | `easyrpg` | `easyrpg` | — | — | — |
| `electron` | Acorn Electron | `electron` | `electron` | — | — | — |
| `emulators` | Emulators | `pcwindows` | `windows` | — | — | — |
| `epic` | Epic Games Store | `pcwindows` | `windows` | — | — | — |
| `famicom` | Nintendo Family Computer | `famicom` | `fc` | 3 | 7 | 22 |
| `fba` | FinalBurn Alpha | `arcade` | `arcade` | 75 | 23 | 143 |
| `fbneo` | FinalBurn Neo | `arcade` | `arcade` | 75 | 23 | 143 |
| `fds` | Nintendo Famicom Disk System | `fds` | `fds` | — | — | — |
| `flash` | Adobe Flash | `flash` | `flash` | — | — | — |
| `fm7` | Fujitsu FM-7 | `fm7` | `fm7` | — | — | — |
| `fmtowns` | Fujitsu FM Towns | `fmtowns` | `fmtowns` | — | — | — |
| `fpinball` | Future Pinball | `fpinball` | `fpinball` | — | — | — |
| `gamate` | Bit Corporation Gamate | `gamate` | `gamate` | — | — | — |
| `gameandwatch` | Nintendo Game and Watch | `gameandwatch` | `gameandwatch` | — | 4950 | — |
| `gamecom` | Tiger Electronics Game.com | `gamecom` | `gamecom` | — | — | — |
| `gamegear` | Sega Game Gear | `gamegear` | `gamegear` | 21 | 20 | 25 |
| `gb` | Nintendo Game Boy | `gb` | `gb` | 9 | 4 | 10 |
| `gba` | Nintendo Game Boy Advance | `gba` | `gba` | 12 | 5 | 12 |
| `gbc` | Nintendo Game Boy Color | `gbc` | `gbc` | 10 | 41 | 11 |
| `gc` | Nintendo GameCube | `gc` | `gc` | 13 | 2 | 14 |
| `genesis` | Sega Genesis | `genesis` | `megadrive` | 1 | 18, 36 | 16 |
| `gmaster` | Hartung Game Master | `gmaster` | `gmaster` | — | — | — |
| `gx4000` | Amstrad GX4000 | `gx4000` | `gx4000` | — | — | — |
| `intellivision` | Mattel Electronics Intellivision | `intellivision` | `intellivision` | — | — | 30 |
| `j2me` | Java 2 Micro Edition (J2ME) | `j2me` | `j2me` | — | 5018 | 64 |
| `kodi` | Kodi Home Theatre Software | `pcwindows` | `windows` | — | — | — |
| `laserdisc` | LaserDisc Games | `daphne`, `arcade` | `daphne` | — | — | — |
| `lcdgames` | LCD Handheld Games | `lcdgames`, `gameandwatch` | `lcdgames` | — | — | — |
| `lowresnx` | LowRes NX Fantasy Console | `lowresnx` | `lowresnx` | — | — | — |
| `lutris` | Lutris Open Gaming Platform | `pc` | `pc` | — | — | — |
| `lutro` | Lutro Game Engine | `lutro` | `lutro` | — | — | — |
| `macintosh` | Apple Macintosh | `macintosh` | `macintosh` | — | — | — |
| `mame` | Multiple Arcade Machine Emulator | `arcade` | `arcade` | 75 | 23 | 143 |
| `mame-advmame` | AdvanceMAME | `arcade` | `arcade` | 75 | 23 | 143 |
| `mark3` | Sega Mark III | `mastersystem` | `mastersystem` | 2 | 35 | 26 |
| `mastersystem` | Sega Master System | `mastersystem` | `mastersystem` | 2 | 35 | 26 |
| `megacd` | Sega Mega-CD | `segacd` | `megacd` | — | 21 | 20 |
| `megacdjp` | Sega Mega-CD | `segacd` | `megacd` | — | 21 | 20 |
| `megadrive` | Sega Mega Drive | `megadrive` | `megadrive` | 1 | 18, 36 | 16 |
| `megadrivejp` | Sega Mega Drive | `megadrive` | `megadrive` | 1 | 18, 36 | 16 |
| `megaduck` | Creatronic Mega Duck | `megaduck` | `megaduck` | — | — | — |
| `mess` | Multi Emulator Super System | `mess` | `mess` | — | — | — |
| `model2` | Sega Model 2 | `arcade` | `arcade` | 75 | 23 | 143 |
| `model3` | Sega Model 3 | `arcade` | `arcade` | 75 | 23 | 143 |
| `moto` | Thomson MO/TO Series | `moto` | `moto` | — | — | — |
| `msx` | MSX | `msx` | `msx` | — | 4929 | 57 |
| `msx1` | MSX1 | `msx` | `msx` | — | 4929 | 57 |
| `msx2` | MSX2 | `msx2` | `msx2` | — | — | — |
| `msxturbor` | MSX Turbo R | `msxturbor` | `msxturbor` | — | — | — |
| `mugen` | M.U.G.E.N Game Engine | `mugen` | `mugen` | — | — | — |
| `multivision` | Othello Multivision | `sg-1000` | `sg-1000` | — | — | — |
| `n3ds` | Nintendo 3DS | `n3ds` | `3ds` | 17 | — | 101 |
| `n64` | Nintendo 64 | `n64` | `n64` | 14 | 3 | 9 |
| `n64dd` | Nintendo 64DD | `n64` | `n64` | 14 | 3 | 9 |
| `naomi` | Sega NAOMI | `arcade` | `arcade` | 75 | 23 | 143 |
| `naomi2` | Sega NAOMI 2 | `arcade` | `arcade` | 75 | 23 | 143 |
| `naomigd` | Sega NAOMI GD-ROM | `arcade` | `arcade` | 75 | 23 | 143 |
| `nds` | Nintendo DS | `nds` | `nds` | 15 | 8 | 44 |
| `neogeo` | SNK Neo Geo | `neogeo` | `neogeo` | 142 | 24 | 36 |
| `neogeocd` | SNK Neo Geo CD | `neogeocd` | `neogeocd` | — | 4956 | 54 |
| `neogeocdjp` | SNK Neo Geo CD | `neogeocd` | `neogeocd` | — | 4956 | 54 |
| `nes` | Nintendo Entertainment System | `nes` | `fc` | 3 | 7 | 22 |
| `ngage` | Nokia N-Gage | `ngage` | `symbian` | — | — | — |
| `ngp` | SNK Neo Geo Pocket | `ngp` | `ngp` | — | 4922 | 52 |
| `ngpc` | SNK Neo Geo Pocket Color | `ngpc` | `ngpc` | — | 4923 | 53 |
| `odyssey2` | Magnavox Odyssey 2 | `odyssey2` | `odyssey2` | — | 4927 | 78 |
| `openbor` | OpenBOR Game Engine | `openbor` | `openbor` | — | — | — |
| `oric` | Tangerine Computer Systems Oric | `oric` | `oric` | — | — | — |
| `palm` | Palm OS | `palm` | `palm` | — | — | — |
| `pc` | IBM PC | `pc` | `pc` | — | — | — |
| `pc88` | NEC PC-8800 Series | `pc88` | `pc88` | — | — | — |
| `pc98` | NEC PC-9800 Series | `pc98` | `pc98` | — | — | — |
| `pcarcade` | PC Arcade Systems | `arcade` | `arcade` | 75 | 23 | 143 |
| `pcengine` | NEC PC Engine | `pcengine` | `pcengine` | 31 | 34 | 40 |
| `pcenginecd` | NEC PC Engine CD | `pcenginecd` | `pcenginecd` | 114 | 4955 | 45 |
| `pcfx` | NEC PC-FX | `pcfx` | `pcfx` | 72 | — | — |
| `pico8` | PICO-8 Fantasy Console | `pico8` | `pico8` | — | — | — |
| `plus4` | Commodore Plus/4 | `plus4` | `plus4` | — | — | — |
| `pokemini` | Nintendo Pokémon Mini | `pokemini` | `pokemonmini` | — | 4957 | 152 |
| `ports` | Ports | `pc`, `pcwindows` | `pc` | — | — | — |
| `ps2` | Sony PlayStation 2 | `ps2` | `ps2` | 58 | 11 | 7 |
| `ps3` | Sony PlayStation 3 | `ps3` | `ps3` | — | 12 | 81 |
| `ps4` | Sony PlayStation 4 | `ps4` | `ps4` | — | 4919 | 141 |
| `psp` | Sony PlayStation Portable | `psp` | `psp` | 61 | 13 | 46 |
| `psvita` | Sony PlayStation Vita | `psvita` | `psvita` | — | 39 | 105 |
| `psx` | Sony PlayStation | `psx` | `ps` | 57 | 10 | 6 |
| `pv1000` | Casio PV-1000 | `pv1000` | `pv1000` | — | — | — |
| `quake` | Quake | `pc`, `pcwindows` | `pc` | — | — | — |
| `samcoupe` | MGT SAM Coupé | `samcoupe` | `samcoupe` | — | — | — |
| `satellaview` | Nintendo Satellaview | `satellaview` | `satellaview` | — | — | — |
| `saturn` | Sega Saturn | `saturn` | `saturn` | 22 | 17 | 23 |
| `saturnjp` | Sega Saturn | `saturn` | `saturn` | — | 17 | 23 |
| `scummvm` | ScummVM Game Engine | `scummvm` | `scummvm` | — | 1 | — |
| `scv` | Epoch Super Cassette Vision | `scv` | `scv` | — | — | — |
| `sega32x` | Sega Mega Drive 32X | `sega32x` | `megadrive32x` | — | — | — |
| `sega32xjp` | Sega Super 32X | `sega32x` | `megadrive32x` | — | — | — |
| `sega32xna` | Sega Genesis 32X | `sega32x` | `megadrive32x` | — | — | — |
| `segacd` | Sega CD | `segacd` | `megacd` | — | 21 | 20 |
| `sfc` | Nintendo SFC (Super Famicom) | `snes` | `sfc` | 4 | 6 | 15 |
| `sg-1000` | Sega SG-1000 | `sg-1000` | `sg-1000` | 109 | — | — |
| `sgb` | Nintendo Super Game Boy | `sgb` | `sgb` | — | — | — |
| `snes` | Nintendo SNES (Super Nintendo) | `snes` | `sfc` | 4 | 6 | 15 |
| `snesna` | Nintendo SNES (Super Nintendo) | `snes` | `sfc` | 4 | 6 | 15 |
| `solarus` | Solarus Game Engine | `solarus` | `solarus` | — | — | — |
| `spectravideo` | Spectravideo | `spectravideo` | `spectravideo` | — | — | — |
| `steam` | Valve Steam | `steam` | `steam` | — | — | — |
| `stv` | Sega Titan Video Game System | `arcade` | `arcade` | 75 | 23 | 143 |
| `sufami` | Bandai SuFami Turbo | `sufami` | `sufami` | — | — | — |
| `supergrafx` | NEC SuperGrafx | `supergrafx` | `supergrafx` | — | — | — |
| `supervision` | Watara Supervision | `supervision` | `supervision` | — | — | — |
| `supracan` | Funtech Super A'Can | `supracan` | `supracan` | — | — | — |
| `switch` | Nintendo Switch | `switch` | `switch` | 225 | 4971 | 203 |
| `symbian` | Symbian | `ngage` | `symbian` | — | — | — |
| `tanodragon` | Tano Dragon | `dragon32` | `dragon32` | — | — | — |
| `tg-cd` | NEC TurboGrafx-CD | `pcenginecd` | `pcenginecd` | — | 4955 | 45 |
| `tg16` | NEC TurboGrafx-16 | `pcengine` | `pcengine` | 31 | 34 | 40 |
| `ti99` | Texas Instruments TI-99 | `ti99` | `ti99` | — | — | — |
| `tic80` | TIC-80 Fantasy Computer | `tic80` | `tic80` | — | — | — |
| `to8` | Thomson TO8 | `moto` | `moto` | — | — | — |
| `triforce` | Namco-Sega-Nintendo Triforce | `arcade` | `arcade` | 75 | 23 | 143 |
| `trs-80` | Tandy TRS-80 | `trs-80` | `trs-80` | — | — | — |
| `type-x` | Taito Type X | `arcade` | `arcade` | 75 | 23 | 143 |
| `uzebox` | Uzebox Open Source Console | `uzebox` | `uzebox` | — | — | — |
| `vectrex` | GCE Vectrex | `vectrex` | `vectrex` | — | 4939 | 37 |
| `vic20` | Commodore VIC-20 | `vic20` | `vic20` | — | 4945 | 43 |
| `videopac` | Philips Videopac G7000 | `odyssey2` | `odyssey2` | — | 4927 | 78 |
| `vircon32` | Vircon32 Virtual Console | `vircon32` | `vircon32` | — | — | — |
| `virtualboy` | Nintendo Virtual Boy | `virtualboy` | `virtualboy` | — | 4918 | 38 |
| `vpinball` | Visual Pinball | `vpinball` | `vpinball` | — | — | — |
| `vsmile` | VTech V.Smile | `vsmile` | `vsmile` | — | — | — |
| `wasm4` | WASM-4 Fantasy Console | `wasm4` | `wasm4` | — | — | — |
| `wii` | Nintendo Wii | `wii` | `wii` | 16 | 9 | 82 |
| `wiiu` | Nintendo Wii U | `wiiu` | `wiiu` | — | 38 | 132 |
| `windows` | Microsoft Windows | `pcwindows` | `windows` | — | — | — |
| `windows3x` | Microsoft Windows 3.x | `windows3x` | `windows3x` | — | — | — |
| `windows9x` | Microsoft Windows 9x | `pcwindows` | `windows` | — | — | — |
| `wonderswan` | Bandai WonderSwan | `wonderswan` | `wonderswan` | — | 4925 | 48 |
| `wonderswancolor` | Bandai WonderSwan Color | `wonderswancolor` | `wonderswancolor` | — | 4926 | 49 |
| `x1` | Sharp X1 | `x1` | `x1` | — | — | — |
| `x68000` | Sharp X68000 | `x68000` | `x68000` | — | — | — |
| `xbox` | Microsoft Xbox | `xbox` | `xbox` | — | 14 | 13 |
| `xbox360` | Microsoft Xbox 360 | `xbox360` | `xbox360` | — | 15 | 69 |
| `xboxone` | Microsoft Xbox One | `xboxone` | `xboxone` | — | — | — |
| `zmachine` | Infocom Z-machine | `zmachine` | `zmachine` | — | — | — |
| `zx81` | Sinclair ZX81 | `zx81` | `zx81` | — | — | — |
| `zxnext` | Sinclair ZX Spectrum Next | `zxnext` | `zxnext` | — | — | — |
| `zxspectrum` | Sinclair ZX Spectrum | `zxspectrum` | `zxspectrum` | — | 4913 | 41 |

## 3. 按 GMM canonical ID 汇总

同一 canonical ID 下可能有多个 ES-DE 目录。此表列出完整归属及资料源静态 ID。

| GMM canonical ID | ES-DE 名称 | ES-DE 目录 | ScreenScraper ID | TheGamesDB ID | MobyGames ID |
|---|---|---|---|---|---|
| `3do` | 3DO Interactive Multiplayer | `3do` | 29 | 25 | 35 |
| `3ds` | Nintendo 3DS | `n3ds` | 17 | — | 101 |
| `adam` | Coleco Adam | `adam` | — | — | — |
| `amiga` | Commodore Amiga; Commodore Amiga 1200; Commodore Amiga 600 | `amiga`, `amiga1200`, `amiga600` | — | 4911 | 19 |
| `amigacd32` | Commodore Amiga CD32 | `amigacd32` | — | 4947 | 56 |
| `amstradcpc` | Amstrad CPC | `amstradcpc` | — | 4914 | 60 |
| `android` | Google Android; Android Apps; Android Games | `android`, `androidapps`, `androidgames` | — | 4916 | 91 |
| `apple2` | Apple II | `apple2` | — | — | — |
| `apple2gs` | Apple IIGS | `apple2gs` | — | — | — |
| `arcade` | Arcade; Sammy Corporation Atomiswave; Console Arcade Systems; Capcom Play System; Capcom Play System I; Capcom Play System II; Capcom Play System III; FinalBurn Alpha; FinalBurn Neo; Multiple Arcade Machine Emulator; AdvanceMAME; Sega Model 2; Sega Model 3; Sega NAOMI; Sega NAOMI 2; Sega NAOMI GD-ROM; PC Arcade Systems; Sega Titan Video Game System; Namco-Sega-Nintendo Triforce; Taito Type X | `arcade`, `atomiswave`, `consolearcade`, `cps`, `cps1`, `cps2`, `cps3`, `fba`, `fbneo`, `mame`, `mame-advmame`, `model2`, `model3`, `naomi`, `naomi2`, `naomigd`, `pcarcade`, `stv`, `triforce`, `type-x` | 75 | 23 | 143 |
| `arcadia` | Emerson Arcadia 2001 | `arcadia` | — | — | — |
| `archimedes` | Acorn Archimedes | `archimedes` | — | — | — |
| `arduboy` | Arduboy Miniature Game System | `arduboy` | — | — | — |
| `astrocde` | Bally Astrocade | `astrocde` | — | — | — |
| `atari2600` | Atari 2600 | `atari2600` | 26 | 22 | 28 |
| `atari5200` | Atari 5200 | `atari5200` | 40 | 26 | 33 |
| `atari7800` | Atari 7800 ProSystem | `atari7800` | 41 | 27 | 34 |
| `atari800` | Atari 800 | `atari800` | — | — | — |
| `atarijaguar` | Atari Jaguar | `atarijaguar` | 27 | 28 | 17 |
| `atarijaguarcd` | Atari Jaguar CD | `atarijaguarcd` | 171 | 29 | — |
| `atarilynx` | Atari Lynx | `atarilynx` | — | 4924 | 18 |
| `atarist` | Atari ST | `atarist` | — | 4937 | 24 |
| `atarixe` | Atari XE | `atarixe` | — | — | — |
| `bbcmicro` | Acorn Computers BBC Micro | `bbcmicro` | — | — | — |
| `c64` | Commodore 64 | `c64` | — | 40 | 27 |
| `cdimono1` | Philips CD-i | `cdimono1` | — | 4917 | 73 |
| `cdtv` | Commodore CDTV | `cdtv` | — | — | — |
| `channelf` | Fairchild Channel F | `channelf` | — | — | — |
| `coco` | Tandy Color Computer | `coco` | — | — | — |
| `colecovision` | Coleco ColecoVision | `colecovision` | — | 31 | 29 |
| `crvision` | VTech CreatiVision | `crvision` | — | — | — |
| `daphne` | Daphne Arcade LaserDisc Emulator; LaserDisc Games | `daphne`, `laserdisc` | — | — | — |
| `dos` | DOS (PC) | `dos` | — | — | 2 |
| `dragon32` | Dragon Data Dragon 32; Tano Dragon | `dragon32`, `tanodragon` | — | — | — |
| `dreamcast` | Sega Dreamcast | `dreamcast` | — | 16 | 8 |
| `easyrpg` | EasyRPG Game Engine | `easyrpg` | — | — | — |
| `electron` | Acorn Electron | `electron` | — | — | — |
| `fc` | Nintendo Family Computer; Nintendo Entertainment System | `famicom`, `nes` | 3 | 7 | 22 |
| `fds` | Nintendo Famicom Disk System | `fds` | — | — | — |
| `flash` | Adobe Flash | `flash` | — | — | — |
| `fm7` | Fujitsu FM-7 | `fm7` | — | — | — |
| `fmtowns` | Fujitsu FM Towns | `fmtowns` | — | — | — |
| `fpinball` | Future Pinball | `fpinball` | — | — | — |
| `gamate` | Bit Corporation Gamate | `gamate` | — | — | — |
| `gameandwatch` | Nintendo Game and Watch | `gameandwatch` | — | 4950 | — |
| `gamecom` | Tiger Electronics Game.com | `gamecom` | — | — | — |
| `gamegear` | Sega Game Gear | `gamegear` | 21 | 20 | 25 |
| `gb` | Nintendo Game Boy | `gb` | 9 | 4 | 10 |
| `gba` | Nintendo Game Boy Advance | `gba` | 12 | 5 | 12 |
| `gbc` | Nintendo Game Boy Color | `gbc` | 10 | 41 | 11 |
| `gc` | Nintendo GameCube | `gc` | 13 | 2 | 14 |
| `gmaster` | Hartung Game Master | `gmaster` | — | — | — |
| `gx4000` | Amstrad GX4000 | `gx4000` | — | — | — |
| `intellivision` | Mattel Electronics Intellivision | `intellivision` | — | — | 30 |
| `j2me` | Java 2 Micro Edition (J2ME) | `j2me` | — | 5018 | 64 |
| `lcdgames` | LCD Handheld Games | `lcdgames` | — | — | — |
| `love` | ChaiLove Game Engine | `chailove` | — | — | — |
| `lowresnx` | LowRes NX Fantasy Console | `lowresnx` | — | — | — |
| `lutro` | Lutro Game Engine | `lutro` | — | — | — |
| `macintosh` | Apple Macintosh | `macintosh` | — | — | — |
| `mastersystem` | Sega Mark III; Sega Master System | `mark3`, `mastersystem` | 2 | 35 | 26 |
| `megacd` | Sega Mega-CD; Sega CD | `megacd`, `megacdjp`, `segacd` | 20 | 21 | 20 |
| `megadrive` | Sega Genesis; Sega Mega Drive | `genesis`, `megadrive`, `megadrivejp` | 1 | 18, 36 | 16 |
| `megaduck` | Creatronic Mega Duck | `megaduck` | — | — | — |
| `mess` | Multi Emulator Super System | `mess` | — | — | — |
| `moto` | Thomson MO/TO Series; Thomson TO8 | `moto`, `to8` | — | — | — |
| `msx` | MSX; MSX1 | `msx`, `msx1` | — | 4929 | 57 |
| `msx2` | MSX2 | `msx2` | — | — | — |
| `msxturbor` | MSX Turbo R | `msxturbor` | — | — | — |
| `mugen` | M.U.G.E.N Game Engine | `mugen` | — | — | — |
| `n64` | Nintendo 64; Nintendo 64DD | `n64`, `n64dd` | 14 | 3 | 9 |
| `naomi` | — | — | — | — | — |
| `nds` | Nintendo DS | `nds` | 15 | 8 | 44 |
| `neogeo` | SNK Neo Geo | `neogeo` | 142 | 24 | 36 |
| `neogeocd` | SNK Neo Geo CD | `neogeocd`, `neogeocdjp` | — | 4956 | 54 |
| `nes` | — | — | 3 | 7 | 22 |
| `ngage` | — | — | — | — | — |
| `ngp` | SNK Neo Geo Pocket | `ngp` | — | 4922 | 52 |
| `ngpc` | SNK Neo Geo Pocket Color | `ngpc` | — | 4923 | 53 |
| `odyssey2` | Magnavox Odyssey 2; Philips Videopac G7000 | `odyssey2`, `videopac` | — | 4927 | 78 |
| `openbor` | OpenBOR Game Engine | `openbor` | — | — | — |
| `oric` | Tangerine Computer Systems Oric | `oric` | — | — | — |
| `palm` | Palm OS | `palm` | — | — | — |
| `pc` | Doom; Lutris Open Gaming Platform; IBM PC; Ports; Quake | `doom`, `lutris`, `pc`, `ports`, `quake` | — | — | — |
| `pc88` | NEC PC-8800 Series | `pc88` | — | — | — |
| `pc98` | NEC PC-9800 Series | `pc98` | — | — | — |
| `pcengine` | NEC PC Engine; NEC TurboGrafx-16 | `pcengine`, `tg16` | 31 | 34 | 40 |
| `pcenginecd` | NEC PC Engine CD; NEC TurboGrafx-CD | `pcenginecd`, `tg-cd` | 114 | 4955 | 45 |
| `pcfx` | NEC PC-FX | `pcfx` | 72 | — | — |
| `pico8` | PICO-8 Fantasy Console | `pico8` | — | — | — |
| `plus4` | Commodore Plus/4 | `plus4` | — | — | — |
| `pokemonmini` | Nintendo Pokémon Mini | `pokemini` | — | 4957 | 152 |
| `prboom` | — | — | — | — | — |
| `ps2` | Sony PlayStation 2 | `ps2` | 58 | 11 | 7 |
| `ps3` | Sony PlayStation 3 | `ps3` | — | 12 | 81 |
| `ps4` | Sony PlayStation 4 | `ps4` | — | 4919 | 141 |
| `psp` | Sony PlayStation Portable | `psp` | 61 | 13 | 46 |
| `pspminis` | — | — | — | — | — |
| `psvita` | Sony PlayStation Vita | `psvita` | — | 39 | 105 |
| `ps` | Sony PlayStation | `psx` | 57 | 10 | 6 |
| `pv1000` | Casio PV-1000 | `pv1000` | — | — | — |
| `samcoupe` | MGT SAM Coupé | `samcoupe` | — | — | — |
| `satellaview` | Nintendo Satellaview | `satellaview` | — | — | — |
| `saturn` | Sega Saturn | `saturn`, `saturnjp` | 22 | 17 | 23 |
| `scummvm` | ScummVM Game Engine | `scummvm` | — | 1 | — |
| `scv` | Epoch Super Cassette Vision | `scv` | — | — | — |
| `megadrive32x` | Sega Mega Drive 32X; Sega Super 32X; Sega Genesis 32X | `sega32x`, `sega32xjp`, `sega32xna` | 19 | 33 | 21 |
| `segacd` | — | — | — | — | — |
| `sfc` | Nintendo SFC (Super Famicom); Nintendo SNES (Super Nintendo) | `sfc`, `snes`, `snesna` | 4 | 6 | 15 |
| `sg-1000` | Othello Multivision; Sega SG-1000 | `multivision`, `sg-1000` | 109 | — | — |
| `sgb` | Nintendo Super Game Boy | `sgb` | — | — | — |
| `snes` | — | — | — | — | — |
| `solarus` | Solarus Game Engine | `solarus` | — | — | — |
| `spectravideo` | Spectravideo | `spectravideo` | — | — | — |
| `steam` | Valve Steam | `steam` | — | — | — |
| `sufami` | Bandai SuFami Turbo | `sufami` | — | — | — |
| `supergrafx` | NEC SuperGrafx | `supergrafx` | — | — | — |
| `supervision` | Watara Supervision | `supervision` | — | — | — |
| `supracan` | Funtech Super A'Can | `supracan` | — | — | — |
| `switch` | Nintendo Switch | `switch` | 225 | 4971 | 203 |
| `symbian` | Nokia N-Gage; Symbian | `ngage`, `symbian` | — | — | — |
| `ti99` | Texas Instruments TI-99 | `ti99` | — | — | — |
| `tic80` | TIC-80 Fantasy Computer | `tic80` | — | — | — |
| `trs-80` | Tandy TRS-80 | `trs-80` | — | — | — |
| `uzebox` | Uzebox Open Source Console | `uzebox` | — | — | — |
| `vectrex` | GCE Vectrex | `vectrex` | — | 4939 | 37 |
| `vic20` | Commodore VIC-20 | `vic20` | — | 4945 | 43 |
| `vircon32` | Vircon32 Virtual Console | `vircon32` | — | — | — |
| `virtualboy` | Nintendo Virtual Boy | `virtualboy` | — | 4918 | 38 |
| `vpinball` | Visual Pinball | `vpinball` | — | — | — |
| `vsmile` | VTech V.Smile | `vsmile` | — | — | — |
| `wasm4` | WASM-4 Fantasy Console | `wasm4` | — | — | — |
| `wii` | Nintendo Wii | `wii` | 16 | 9 | 82 |
| `wiiu` | Nintendo Wii U | `wiiu` | — | 38 | 132 |
| `windows` | Adventure Game Studio Game Engine; Desktop Applications; Emulators; Epic Games Store; Kodi Home Theatre Software; Microsoft Windows; Microsoft Windows 9x | `ags`, `desktop`, `emulators`, `epic`, `kodi`, `windows`, `windows9x` | — | — | — |
| `windows3x` | Microsoft Windows 3.x | `windows3x` | — | — | — |
| `wonderswan` | Bandai WonderSwan | `wonderswan` | — | 4925 | 48 |
| `wonderswancolor` | Bandai WonderSwan Color | `wonderswancolor` | — | 4926 | 49 |
| `x1` | Sharp X1 | `x1` | — | — | — |
| `x68000` | Sharp X68000 | `x68000` | — | — | — |
| `xbox` | Microsoft Xbox | `xbox` | — | 14 | 13 |
| `xbox360` | Microsoft Xbox 360 | `xbox360` | — | 15 | 69 |
| `xboxone` | Microsoft Xbox One | `xboxone` | — | — | — |
| `zmachine` | Infocom Z-machine | `zmachine` | — | — | — |
| `zx81` | Sinclair ZX81 | `zx81` | — | — | — |
| `zxnext` | Sinclair ZX Spectrum Next | `zxnext` | — | — | — |
| `zxspectrum` | Sinclair ZX Spectrum | `zxspectrum` | — | 4913 | 41 |

## 4. 本次确认的平台规范名称

以下名称是 GMM canonical ID，左侧所有目录/输入名称统一归入右侧规范 ID：

| GMM 规范 ID | 归入该平台的 ES-DE 目录或名称 |
|---|---|
| `arcade` | `arcade`、`naomi`、`naomi2`、`naomigd`、`atomiswave`，以及原有共享 arcade tag 的街机目录 |
| `fc` | `famicom`、`nes`、`fc` |
| `megacd` | `megacd`、`megacdjp`、`segacd` |
| `sfc` | `sfc`、`snes`、`snesna` |
| `megadrive32x` | `sega32x`、`sega32xjp`、`sega32xna`、`32x` |
| `symbian` | `symbian`、`ngage` |
| `ps` | `ps`、`psx`、`ps1` |

以上是 GMM 内部规范键，不会改变 ES-DE 原始目录名或 platform tag；它们仍会在清单中分别保留，以便识别 ROM 目录和追踪来源。

## 5. 资料源 ID 与名称匹配规则

### ScreenScraper
- 静态 ID 以第 2、3 节为准；例如 `fc` 对应原 NES 系统 ID `3`，`sfc` 对应原 SNES 系统 ID `4`，`megacd` 对应 Mega-CD 系统 ID `20`，`megadrive32x` 对应 Megadrive 32X 系统 ID `19`，`3do` 对应 Panasonic 3DO 系统 ID `29`，`atari2600/5200/7800` 对应 `26/40/41`，`atarijaguar/atarijaguarcd` 对应 `27/171`，`pcenginecd/pcfx` 对应 `114/72`，`saturn` 对应 `22`，`sg-1000` 对应 `109`，`ps` 对应原 PlayStation 系统 ID `57`，`arcade` 继续使用通用街机系统 ID `75`。
- 其他平台可利用 GMM 显示名、ES-DE 目录名、完整名称、唯一 tag 和 ScreenScraper 专用别名，与运行时系统清单进行名称匹配；只有唯一匹配才采用。
- 混合街机目录继续使用既有单系统查询顺序（Hash 优先、文件名 fallback），不对所有街机硬件系统进行 fan-out 请求。

### TheGamesDB
- 静态 ID 以表格为准；例如 `fc`、`sfc`、`megacd`、`megadrive32x` 分别沿用原有 NES、SNES、Sega CD、32X 平台编号。
- 一个 canonical ID 对应多个 ID 时全部列出。
- 专用名称别名与 ES-DE 目录名/完整名称共同用于匹配；未列出的 ID 不应自行推断。

### MobyGames
- 静态 ID 以表格为准；规范 ID 更名不改变资料源原有编号。
- 另有专用名称别名。查询时优先通过 MobyGames `/platforms` 运行时目录按规范名称/别名解析真实平台 ID；静态 ID 仅在目录中验证存在后作为回退。无法唯一解析的平台会明确报错，不再省略 `platform` 参数后进行无平台限制的搜索。

### IGDB
- 映射代码配置平台名称别名（包括 ES-DE 目录名/完整名称），不是 GMM 自行维护的 IGDB 数字 ID 表。
- NAOMI 系列及 Atomiswave 作为 `arcade` 的名称别名处理；本文不臆造 IGDB ID。

### LaunchBox
- 使用 ES-DE 名称/目录名及 LaunchBox 专用别名。
- 平台名称需与 LaunchBox 本地数据库中实际存在的 `Games.Platform` 名称匹配；优先采用唯一匹配，不假定数据库平台名称。

### ArcadeDB
- 仅对通用 `arcade` 平台开放；NAOMI、NAOMI 2、NAOMI GD-ROM、Atomiswave 的目录归类到该 canonical ID。

### GameTDB
- 仅对代码明确支持的 Nintendo 平台开放：`nds`、`3ds`、`wii`、`gc`。

### GitHub Raw
- 可用性依据 GMM 当前映射的 Libretro thumbnail repositories 检查；不能仅因某个平台存在于 ES-DE 清单，就推断一定有对应仓库。

### SteamGridDB、Steam、GOG
- 采用标题检索策略，不向这些标题型资料源传入臆造的平台数字 ID。
- Steam/GOG 的平台适用范围仍按代码中的 PC 平台限制处理。

## 6. GMM 平台定义与扩展名

GMM 以 `PlatformDefinition.cs` 的 built-in 平台为基础，再由 ES-DE snapshot 扩展：
- 同一 canonical ID 下各 ES-DE 目录的 ROM 扩展名会合并；
- 已有平台定义会保留并补充扩展名；
- 尚无内置定义的平台会根据 ES-DE 名称创建定义。

本次规范键变更同步调整了 GMM 内置定义和资料源映射字典，避免旧 canonical ID 与新规范键并存。ES-DE 原始目录名和 tag 仍原样保留。

## 7. 数据来源与维护

- ES-DE snapshot：`src/GameMetadataManager/Resources/EsDeSystems.json`。
- canonical ID、目录别名和 tag 唯一性规则：`src/GameMetadataManager/Domain/EsDeSystemCatalog.cs`。
- GMM built-in 平台定义及扩展名合并：`src/GameMetadataManager/Domain/PlatformDefinition.cs`。
- ScreenScraper、TheGamesDB、MobyGames 静态 ID 与资料源名称别名：`src/GameMetadataManager/Services/ProviderPlatformMappings.cs`；MobyGames 运行时平台目录解析：`src/GameMetadataManager/Services/MobyGamesClient.cs`。
- ScreenScraper 运行时 union 及唯一名称回退：`src/GameMetadataManager/Services/UnifiedPlatformDatabase.cs`。

**维护要求：** 修改平台目录、tag、canonical ID、资料源 ID 或资料源别名时，应同步更新本文，并检查共享 tag、区域目录和街机目录没有被错误合并。尚未验证的资料源映射应保持空白，不填写猜测值。
