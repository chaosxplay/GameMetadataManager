# GMM 统一游戏平台对应表

> 对应代码版本：PR [#70 — Add unified ES-DE and ScreenScraper platform database](https://github.com/chaosxplay/GameMetadataManager/pull/70)，分支 `feature/unified-platform-database`。  
> 本文依据该分支的 `EsDeSystems.json`、`EsDeSystemCatalog.cs`、`PlatformDefinition.cs` 与 `ProviderPlatformMappings.cs` 整理；代码映射更新时应同步更新本文。

## 1. 字段定义

GMM 将以下概念分开保存，不可互相替代：

- **ES-DE 目录名**：ROM 文件夹使用的系统目录名，例如 `n3ds`、`famicom`、`mame`。
- **ES-DE platform tag**：ES-DE 系统配置中的 `platformIds`。一个 tag 可能被多个目录共享。
- **GMM canonical ID**：GMM 内部统一平台键，用于平台识别、资料源映射和扩展名归类。
- **资料源 ID**：各资料源自己的系统/平台编号，只在对应资料源内有效。
- **资料源名称/别名**：用于名称匹配的文本，不等同于资料源 ID。

相同 ES-DE tag 不代表相同 GMM 平台。街机目录可能共享 `arcade` tag，但目录及硬件系统仍分别保留；NAOMI、NAOMI 2、NAOMI GD-ROM 也保持独立 canonical ID。共享 tag 的名称匹配会排除歧义项。

## 2. 完整 ES-DE 系统目录清单（195 项）

逐项列出 snapshot 中的全部 ES-DE 目录。资料源 ID 栏只显示代码中明确配置的静态 ID；“—”表示没有静态 ID 配置，不代表资料源一定没有对应平台。ScreenScraper 运行时还会与其系统清单合并，并在名称/别名唯一匹配时动态解析。

| ES-DE 目录名 | ES-DE 完整名称 | ES-DE platform tag | GMM canonical ID | ScreenScraper ID | TheGamesDB ID | MobyGames ID |
|---|---|---|---|---|---|---|
| `3do` | 3DO Interactive Multiplayer | `3do` | `3do` | — | 25, amiga, 4911, amigacd32, 4947 | 35, amiga, 19, amigacd32, 56 |
| `adam` | Coleco Adam | `adam` | `adam` | — | — | — |
| `ags` | Adventure Game Studio Game Engine | `pcwindows` | `windows` | — | — | — |
| `amiga` | Commodore Amiga | `amiga` | `amiga` | — | — | — |
| `amiga1200` | Commodore Amiga 1200 | `amiga` | `amiga` | — | — | — |
| `amiga600` | Commodore Amiga 600 | `amiga` | `amiga` | — | — | — |
| `amigacd32` | Commodore Amiga CD32 | `amigacd32` | `amigacd32` | — | — | — |
| `amstradcpc` | Amstrad CPC | `amstradcpc` | `amstradcpc` | — | 4914, android, 4916, arcade, 23 | 60, arcade, 143, atari2600, 28 |
| `android` | Google Android | `android` | `android` | — | — | 91, pokemonmini, 152 |
| `androidapps` | Android Apps | `android` | `android` | — | — | 91, pokemonmini, 152 |
| `androidgames` | Android Games | `android` | `android` | — | — | 91, pokemonmini, 152 |
| `apple2` | Apple II | `apple2` | `apple2` | — | — | — |
| `apple2gs` | Apple IIGS | `apple2gs` | `apple2gs` | — | — | — |
| `arcade` | Arcade | `arcade` | `arcade` | 75 | — | — |
| `arcadia` | Emerson Arcadia 2001 | `arcadia` | `arcadia` | — | — | — |
| `archimedes` | Acorn Archimedes | `archimedes` | `archimedes` | — | — | — |
| `arduboy` | Arduboy Miniature Game System | `arduboy` | `arduboy` | — | — | — |
| `astrocde` | Bally Astrocade | `astrocde` | `astrocde` | — | — | — |
| `atari2600` | Atari 2600 | `atari2600` | `atari2600` | — | 22, atari5200, 26, atari7800, 27 | — |
| `atari5200` | Atari 5200 | `atari5200` | `atari5200` | — | — | 33, atari7800, 34, atarilynx, 18 |
| `atari7800` | Atari 7800 ProSystem | `atari7800` | `atari7800` | — | — | — |
| `atari800` | Atari 800 | `atari800` | `atari800` | — | — | — |
| `atarijaguar` | Atari Jaguar | `atarijaguar` | `atarijaguar` | — | 28, atarijaguarcd, 29, atarilynx, 4924 | 17, atarist, 24, c64, 27 |
| `atarijaguarcd` | Atari Jaguar CD | `atarijaguarcd` | `atarijaguarcd` | — | — | — |
| `atarilynx` | Atari Lynx | `atarilynx` | `atarilynx` | — | — | — |
| `atarist` | Atari ST | `atarist` | `atarist` | — | 4937, c64, 40, cdimono1, 4917 | — |
| `atarixe` | Atari XE | `atarixe` | `atarixe` | — | — | — |
| `atomiswave` | Sammy Corporation Atomiswave | `arcade` | `atomiswave` | — | — | — |
| `bbcmicro` | Acorn Computers BBC Micro | `bbcmicro` | `bbcmicro` | — | — | — |
| `c64` | Commodore 64 | `c64` | `c64` | — | — | — |
| `cdimono1` | Philips CD-i | `cdimono1` | `cdimono1` | — | — | — |
| `cdtv` | Commodore CDTV | `cdtv` | `cdtv` | — | — | — |
| `chailove` | ChaiLove Game Engine | `love` | `love` | — | — | — |
| `channelf` | Fairchild Channel F | `channelf` | `channelf` | — | — | — |
| `coco` | Tandy Color Computer | `coco` | `coco` | — | — | — |
| `colecovision` | Coleco ColecoVision | `colecovision` | `colecovision` | — | 31, dreamcast, 16, gameandwatch, 4950 | — |
| `consolearcade` | Console Arcade Systems | `arcade` | `arcade` | 75 | — | — |
| `cps` | Capcom Play System | `arcade` | `arcade` | 75 | — | — |
| `cps1` | Capcom Play System I | `arcade` | `arcade` | 75 | — | — |
| `cps2` | Capcom Play System II | `arcade` | `arcade` | 75 | — | — |
| `cps3` | Capcom Play System III | `arcade` | `arcade` | 75 | — | — |
| `crvision` | VTech CreatiVision | `crvision` | `crvision` | — | — | — |
| `daphne` | Daphne Arcade LaserDisc Emulator | `daphne`, `arcade` | `daphne` | — | — | — |
| `desktop` | Desktop Applications | `pcwindows` | `windows` | — | — | — |
| `doom` | Doom | `pc`, `pcwindows` | `pc` | — | — | — |
| `dos` | DOS (PC) | `dos` | `dos` | — | — | — |
| `dragon32` | Dragon Data Dragon 32 | `dragon32` | `dragon32` | — | — | — |
| `dreamcast` | Sega Dreamcast | `dreamcast` | `dreamcast` | — | — | 8, segacd, 20, 32x, 21 |
| `easyrpg` | EasyRPG Game Engine | `easyrpg` | `easyrpg` | — | — | — |
| `electron` | Acorn Electron | `electron` | `electron` | — | — | — |
| `emulators` | Emulators | `pcwindows` | `windows` | — | — | — |
| `epic` | Epic Games Store | `pcwindows` | `windows` | — | — | — |
| `famicom` | Nintendo Family Computer | `famicom` | `nes` | 3 | — | 22, snes, 15, n64, 9, gc, 14 |
| `fba` | FinalBurn Alpha | `arcade` | `arcade` | 75 | — | — |
| `fbneo` | FinalBurn Neo | `arcade` | `arcade` | 75 | — | — |
| `fds` | Nintendo Famicom Disk System | `fds` | `fds` | — | — | — |
| `flash` | Adobe Flash | `flash` | `flash` | — | — | — |
| `fm7` | Fujitsu FM-7 | `fm7` | `fm7` | — | — | — |
| `fmtowns` | Fujitsu FM Towns | `fmtowns` | `fmtowns` | — | — | — |
| `fpinball` | Future Pinball | `fpinball` | `fpinball` | — | — | — |
| `gamate` | Bit Corporation Gamate | `gamate` | `gamate` | — | — | — |
| `gameandwatch` | Nintendo Game and Watch | `gameandwatch` | `gameandwatch` | — | — | — |
| `gamecom` | Tiger Electronics Game.com | `gamecom` | `gamecom` | — | — | — |
| `gamegear` | Sega Game Gear | `gamegear` | `gamegear` | 21 | 20, gb, 4, gba, 5, gbc, 41 | — |
| `gb` | Nintendo Game Boy | `gb` | `gb` | 9 | — | 10, gbc, 11, gba, 12, nds, 44 |
| `gba` | Nintendo Game Boy Advance | `gba` | `gba` | 12 | — | — |
| `gbc` | Nintendo Game Boy Color | `gbc` | `gbc` | 10 | — | — |
| `gc` | Nintendo GameCube | `gc` | `gc` | 13 | 2, j2me, 5018, mastersystem, 35 | — |
| `genesis` | Sega Genesis | `genesis` | `megadrive` | 1 | 18, 36, msx, 4929, n64, 3 | 16, mastersystem, 26, saturn, 23 |
| `gmaster` | Hartung Game Master | `gmaster` | `gmaster` | — | — | — |
| `gx4000` | Amstrad GX4000 | `gx4000` | `gx4000` | — | — | — |
| `intellivision` | Mattel Electronics Intellivision | `intellivision` | `intellivision` | — | — | 30, odyssey2, 78, vectrex, 37 |
| `j2me` | Java 2 Micro Edition (J2ME) | `j2me` | `j2me` | — | — | — |
| `kodi` | Kodi Home Theatre Software | `pcwindows` | `windows` | — | — | — |
| `laserdisc` | LaserDisc Games | `daphne`, `arcade` | `daphne` | — | — | — |
| `lcdgames` | LCD Handheld Games | `lcdgames`, `gameandwatch` | `lcdgames` | — | — | — |
| `lowresnx` | LowRes NX Fantasy Console | `lowresnx` | `lowresnx` | — | — | — |
| `lutris` | Lutris Open Gaming Platform | `pc` | `pc` | — | — | — |
| `lutro` | Lutro Game Engine | `lutro` | `lutro` | — | — | — |
| `macintosh` | Apple Macintosh | `macintosh` | `macintosh` | — | — | — |
| `mame` | Multiple Arcade Machine Emulator | `arcade` | `arcade` | 75 | — | — |
| `mame-advmame` | AdvanceMAME | `arcade` | `arcade` | 75 | — | — |
| `mark3` | Sega Mark III | `mastersystem` | `mastersystem` | 2 | — | — |
| `mastersystem` | Sega Master System | `mastersystem` | `mastersystem` | 2 | — | — |
| `megacd` | Sega Mega-CD | `segacd` | `segacd` | — | — | — |
| `megacdjp` | Sega Mega-CD | `segacd` | `segacd` | — | — | — |
| `megadrive` | Sega Mega Drive | `megadrive` | `megadrive` | 1 | 18, 36, msx, 4929, n64, 3 | 16, mastersystem, 26, saturn, 23 |
| `megadrivejp` | Sega Mega Drive | `megadrive` | `megadrive` | 1 | 18, 36, msx, 4929, n64, 3 | 16, mastersystem, 26, saturn, 23 |
| `megaduck` | Creatronic Mega Duck | `megaduck` | `megaduck` | — | — | — |
| `mess` | Multi Emulator Super System | `mess` | `mess` | — | — | — |
| `model2` | Sega Model 2 | `arcade` | `arcade` | 75 | — | — |
| `model3` | Sega Model 3 | `arcade` | `arcade` | 75 | — | — |
| `moto` | Thomson MO/TO Series | `moto` | `moto` | — | — | — |
| `msx` | MSX | `msx` | `msx` | — | — | — |
| `msx1` | MSX1 | `msx` | `msx` | — | — | — |
| `msx2` | MSX2 | `msx2` | `msx2` | — | — | — |
| `msxturbor` | MSX Turbo R | `msxturbor` | `msxturbor` | — | — | — |
| `mugen` | M.U.G.E.N Game Engine | `mugen` | `mugen` | — | — | — |
| `multivision` | Othello Multivision | `sg-1000` | `sg-1000` | — | — | — |
| `n3ds` | Nintendo 3DS | `n3ds` | `3ds` | 17 | — | 101, virtualboy, 38, gamegear, 25 |
| `n64` | Nintendo 64 | `n64` | `n64` | 14 | — | — |
| `n64dd` | Nintendo 64DD | `n64` | `n64` | 14 | — | — |
| `naomi` | Sega NAOMI | `arcade` | `naomi` | — | — | — |
| `naomi2` | Sega NAOMI 2 | `arcade` | `naomi2` | — | — | — |
| `naomigd` | Sega NAOMI GD-ROM | `arcade` | `naomigd` | — | — | — |
| `nds` | Nintendo DS | `nds` | `nds` | 15 | 8, neogeo, 24, neogeocd, 4956 | — |
| `neogeo` | SNK Neo Geo | `neogeo` | `neogeo` | 142 | — | 36, neogeocd, 54, pcengine, 40 |
| `neogeocd` | SNK Neo Geo CD | `neogeocd` | `neogeocd` | — | — | — |
| `neogeocdjp` | SNK Neo Geo CD | `neogeocd` | `neogeocd` | — | — | — |
| `nes` | Nintendo Entertainment System | `nes` | `nes` | 3 | — | 22, snes, 15, n64, 9, gc, 14 |
| `ngage` | Nokia N-Gage | `ngage` | `ngage` | — | — | — |
| `ngp` | SNK Neo Geo Pocket | `ngp` | `ngp` | — | 4922, ngpc, 4923, nes, 7 | 52, ngpc, 53, msx, 57 |
| `ngpc` | SNK Neo Geo Pocket Color | `ngpc` | `ngpc` | — | — | — |
| `odyssey2` | Magnavox Odyssey 2 | `odyssey2` | `odyssey2` | — | 4927, pcengine, 34, pcenginecd, 4955 | — |
| `openbor` | OpenBOR Game Engine | `openbor` | `openbor` | — | — | — |
| `oric` | Tangerine Computer Systems Oric | `oric` | `oric` | — | — | — |
| `palm` | Palm OS | `palm` | `palm` | — | — | — |
| `pc` | IBM PC | `pc` | `pc` | — | — | — |
| `pc88` | NEC PC-8800 Series | `pc88` | `pc88` | — | — | — |
| `pc98` | NEC PC-9800 Series | `pc98` | `pc98` | — | — | — |
| `pcarcade` | PC Arcade Systems | `arcade` | `arcade` | 75 | — | — |
| `pcengine` | NEC PC Engine | `pcengine` | `pcengine` | 31 | — | — |
| `pcenginecd` | NEC PC Engine CD | `pcenginecd` | `pcenginecd` | — | — | 45, wonderswan, 48, wonderswancolor, 49 |
| `pcfx` | NEC PC-FX | `pcfx` | `pcfx` | — | — | — |
| `pico8` | PICO-8 Fantasy Console | `pico8` | `pico8` | — | — | — |
| `plus4` | Commodore Plus/4 | `plus4` | `plus4` | — | — | — |
| `pokemini` | Nintendo Pokémon Mini | `pokemini` | `pokemonmini` | — | — | — |
| `ports` | Ports | `pc`, `pcwindows` | `pc` | — | — | — |
| `ps2` | Sony PlayStation 2 | `ps2` | `ps2` | 58 | 11, ps3, 12, ps4, 4919, psp, 13 | — |
| `ps3` | Sony PlayStation 3 | `ps3` | `ps3` | — | — | — |
| `ps4` | Sony PlayStation 4 | `ps4` | `ps4` | — | — | — |
| `psp` | Sony PlayStation Portable | `psp` | `psp` | 61 | — | 46, psvita, 105, xbox, 13, xbox360, 69 |
| `psvita` | Sony PlayStation Vita | `psvita` | `psvita` | — | 39, psx, 10, pokemonmini, 4957 | — |
| `psx` | Sony PlayStation | `psx` | `psx` | 57 | — | 6, ps2, 7, ps3, 81, ps4, 141 |
| `pv1000` | Casio PV-1000 | `pv1000` | `pv1000` | — | — | — |
| `quake` | Quake | `pc`, `pcwindows` | `pc` | — | — | — |
| `samcoupe` | MGT SAM Coupé | `samcoupe` | `samcoupe` | — | — | — |
| `satellaview` | Nintendo Satellaview | `satellaview` | `satellaview` | — | — | — |
| `saturn` | Sega Saturn | `saturn` | `saturn` | — | 17, scummvm, 1, segacd, 21 | — |
| `saturnjp` | Sega Saturn | `saturn` | `saturn` | — | 17, scummvm, 1, segacd, 21 | — |
| `scummvm` | ScummVM Game Engine | `scummvm` | `scummvm` | — | — | — |
| `scv` | Epoch Super Cassette Vision | `scv` | `scv` | — | — | — |
| `sega32x` | Sega Mega Drive 32X | `sega32x` | `32x` | — | — | — |
| `sega32xjp` | Sega Super 32X | `sega32x` | `32x` | — | — | — |
| `sega32xna` | Sega Genesis 32X | `sega32x` | `32x` | — | — | — |
| `segacd` | Sega CD | `segacd` | `segacd` | — | — | — |
| `sfc` | Nintendo SFC (Super Famicom) | `snes` | `snes` | 4 | 6, switch, 4971, 32x, 33 | — |
| `sg-1000` | Sega SG-1000 | `sg-1000` | `sg-1000` | — | — | — |
| `sgb` | Nintendo Super Game Boy | `sgb` | `sgb` | — | — | — |
| `snes` | Nintendo SNES (Super Nintendo) | `snes` | `snes` | 4 | 6, switch, 4971, 32x, 33 | — |
| `snesna` | Nintendo SNES (Super Nintendo) | `snes` | `snes` | 4 | 6, switch, 4971, 32x, 33 | — |
| `solarus` | Solarus Game Engine | `solarus` | `solarus` | — | — | — |
| `spectravideo` | Spectravideo | `spectravideo` | `spectravideo` | — | — | — |
| `steam` | Valve Steam | `steam` | `steam` | — | — | — |
| `stv` | Sega Titan Video Game System | `arcade` | `arcade` | 75 | — | — |
| `sufami` | Bandai SuFami Turbo | `sufami` | `sufami` | — | — | — |
| `supergrafx` | NEC SuperGrafx | `supergrafx` | `supergrafx` | — | — | — |
| `supervision` | Watara Supervision | `supervision` | `supervision` | — | — | — |
| `supracan` | Funtech Super A'Can | `supracan` | `supracan` | — | — | — |
| `switch` | Nintendo Switch | `switch` | `switch` | 225 | — | — |
| `symbian` | Symbian | `ngage` | `ngage` | — | — | — |
| `tanodragon` | Tano Dragon | `dragon32` | `dragon32` | — | — | — |
| `tg-cd` | NEC TurboGrafx-CD | `pcenginecd` | `pcenginecd` | — | — | 45, wonderswan, 48, wonderswancolor, 49 |
| `tg16` | NEC TurboGrafx-16 | `pcengine` | `pcengine` | 31 | — | — |
| `ti99` | Texas Instruments TI-99 | `ti99` | `ti99` | — | — | — |
| `tic80` | TIC-80 Fantasy Computer | `tic80` | `tic80` | — | — | — |
| `to8` | Thomson TO8 | `moto` | `moto` | — | — | — |
| `triforce` | Namco-Sega-Nintendo Triforce | `arcade` | `arcade` | 75 | — | — |
| `trs-80` | Tandy TRS-80 | `trs-80` | `trs-80` | — | — | — |
| `type-x` | Taito Type X | `arcade` | `arcade` | 75 | — | — |
| `uzebox` | Uzebox Open Source Console | `uzebox` | `uzebox` | — | — | — |
| `vectrex` | GCE Vectrex | `vectrex` | `vectrex` | — | — | — |
| `vic20` | Commodore VIC-20 | `vic20` | `vic20` | — | 4945, vectrex, 4939, virtualboy, 4918 | 43, cdimono1, 73, colecovision, 29 |
| `videopac` | Philips Videopac G7000 | `odyssey2` | `odyssey2` | — | 4927, pcengine, 34, pcenginecd, 4955 | — |
| `vircon32` | Vircon32 Virtual Console | `vircon32` | `vircon32` | — | — | — |
| `virtualboy` | Nintendo Virtual Boy | `virtualboy` | `virtualboy` | — | — | — |
| `vpinball` | Visual Pinball | `vpinball` | `vpinball` | — | — | — |
| `vsmile` | VTech V.Smile | `vsmile` | `vsmile` | — | — | — |
| `wasm4` | WASM-4 Fantasy Console | `wasm4` | `wasm4` | — | — | — |
| `wii` | Nintendo Wii | `wii` | `wii` | 16 | 9, wiiu, 38, wonderswan, 4925 | 82, wiiu, 132, switch, 203 |
| `wiiu` | Nintendo Wii U | `wiiu` | `wiiu` | — | — | — |
| `windows` | Microsoft Windows | `pcwindows` | `windows` | — | — | — |
| `windows3x` | Microsoft Windows 3.x | `windows3x` | `windows3x` | — | — | — |
| `windows9x` | Microsoft Windows 9x | `pcwindows` | `windows` | — | — | — |
| `wonderswan` | Bandai WonderSwan | `wonderswan` | `wonderswan` | — | — | — |
| `wonderswancolor` | Bandai WonderSwan Color | `wonderswancolor` | `wonderswancolor` | — | 4926, xbox, 14, xbox360, 15 | — |
| `x1` | Sharp X1 | `x1` | `x1` | — | — | — |
| `x68000` | Sharp X68000 | `x68000` | `x68000` | — | — | — |
| `xbox` | Microsoft Xbox | `xbox` | `xbox` | — | — | — |
| `xbox360` | Microsoft Xbox 360 | `xbox360` | `xbox360` | — | — | — |
| `xboxone` | Microsoft Xbox One | `xboxone` | `xboxone` | — | — | — |
| `zmachine` | Infocom Z-machine | `zmachine` | `zmachine` | — | — | — |
| `zx81` | Sinclair ZX81 | `zx81` | `zx81` | — | — | — |
| `zxnext` | Sinclair ZX Spectrum Next | `zxnext` | `zxnext` | — | — | — |
| `zxspectrum` | Sinclair ZX Spectrum | `zxspectrum` | `zxspectrum` | — | 4913 | 41, dos, 2, j2me, 64 |

## 3. 按 GMM canonical ID 汇总

同一个 canonical ID 可以对应多个 ES-DE 目录（例如区域目录或别名目录）。下表汇总目录归属及代码内静态资料源 ID。

| GMM canonical ID | ES-DE 名称 | 对应 ES-DE 目录 | ScreenScraper ID | TheGamesDB ID | MobyGames ID |
|---|---|---|---|---|---|
| `32x` | Sega Mega Drive 32X; Sega Super 32X; Sega Genesis 32X | `sega32x`, `sega32xjp`, `sega32xna` | — | — | — |
| `3do` | 3DO Interactive Multiplayer | `3do` | — | 25, amiga, 4911, amigacd32, 4947 | 35, amiga, 19, amigacd32, 56 |
| `3ds` | Nintendo 3DS | `n3ds` | 17 | — | 101, virtualboy, 38, gamegear, 25 |
| `adam` | Coleco Adam | `adam` | — | — | — |
| `amiga` | Commodore Amiga; Commodore Amiga 1200; Commodore Amiga 600 | `amiga`, `amiga1200`, `amiga600` | — | — | — |
| `amigacd32` | Commodore Amiga CD32 | `amigacd32` | — | — | — |
| `amstradcpc` | Amstrad CPC | `amstradcpc` | — | 4914, android, 4916, arcade, 23 | 60, arcade, 143, atari2600, 28 |
| `android` | Google Android; Android Apps; Android Games | `android`, `androidapps`, `androidgames` | — | — | 91, pokemonmini, 152 |
| `apple2` | Apple II | `apple2` | — | — | — |
| `apple2gs` | Apple IIGS | `apple2gs` | — | — | — |
| `arcade` | Arcade; Console Arcade Systems; Capcom Play System; Capcom Play System I; Capcom Play System II; Capcom Play System III; FinalBurn Alpha; FinalBurn Neo; Multiple Arcade Machine Emulator; AdvanceMAME; Sega Model 2; Sega Model 3; PC Arcade Systems; Sega Titan Video Game System; Namco-Sega-Nintendo Triforce; Taito Type X | `arcade`, `consolearcade`, `cps`, `cps1`, `cps2`, `cps3`, `fba`, `fbneo`, `mame`, `mame-advmame`, `model2`, `model3`, `pcarcade`, `stv`, `triforce`, `type-x` | 75 | — | — |
| `arcadia` | Emerson Arcadia 2001 | `arcadia` | — | — | — |
| `archimedes` | Acorn Archimedes | `archimedes` | — | — | — |
| `arduboy` | Arduboy Miniature Game System | `arduboy` | — | — | — |
| `astrocde` | Bally Astrocade | `astrocde` | — | — | — |
| `atari2600` | Atari 2600 | `atari2600` | — | 22, atari5200, 26, atari7800, 27 | — |
| `atari5200` | Atari 5200 | `atari5200` | — | — | 33, atari7800, 34, atarilynx, 18 |
| `atari7800` | Atari 7800 ProSystem | `atari7800` | — | — | — |
| `atari800` | Atari 800 | `atari800` | — | — | — |
| `atarijaguar` | Atari Jaguar | `atarijaguar` | — | 28, atarijaguarcd, 29, atarilynx, 4924 | 17, atarist, 24, c64, 27 |
| `atarijaguarcd` | Atari Jaguar CD | `atarijaguarcd` | — | — | — |
| `atarilynx` | Atari Lynx | `atarilynx` | — | — | — |
| `atarist` | Atari ST | `atarist` | — | 4937, c64, 40, cdimono1, 4917 | — |
| `atarixe` | Atari XE | `atarixe` | — | — | — |
| `atomiswave` | Sammy Corporation Atomiswave | `atomiswave` | — | — | — |
| `bbcmicro` | Acorn Computers BBC Micro | `bbcmicro` | — | — | — |
| `c64` | Commodore 64 | `c64` | — | — | — |
| `cdimono1` | Philips CD-i | `cdimono1` | — | — | — |
| `cdtv` | Commodore CDTV | `cdtv` | — | — | — |
| `channelf` | Fairchild Channel F | `channelf` | — | — | — |
| `coco` | Tandy Color Computer | `coco` | — | — | — |
| `colecovision` | Coleco ColecoVision | `colecovision` | — | 31, dreamcast, 16, gameandwatch, 4950 | — |
| `crvision` | VTech CreatiVision | `crvision` | — | — | — |
| `daphne` | Daphne Arcade LaserDisc Emulator; LaserDisc Games | `daphne`, `laserdisc` | — | — | — |
| `dos` | DOS (PC) | `dos` | — | — | — |
| `dragon32` | Dragon Data Dragon 32; Tano Dragon | `dragon32`, `tanodragon` | — | — | — |
| `dreamcast` | Sega Dreamcast | `dreamcast` | — | — | 8, segacd, 20, 32x, 21 |
| `easyrpg` | EasyRPG Game Engine | `easyrpg` | — | — | — |
| `electron` | Acorn Electron | `electron` | — | — | — |
| `fds` | Nintendo Famicom Disk System | `fds` | — | — | — |
| `flash` | Adobe Flash | `flash` | — | — | — |
| `fm7` | Fujitsu FM-7 | `fm7` | — | — | — |
| `fmtowns` | Fujitsu FM Towns | `fmtowns` | — | — | — |
| `fpinball` | Future Pinball | `fpinball` | — | — | — |
| `gamate` | Bit Corporation Gamate | `gamate` | — | — | — |
| `gameandwatch` | Nintendo Game and Watch | `gameandwatch` | — | — | — |
| `gamecom` | Tiger Electronics Game.com | `gamecom` | — | — | — |
| `gamegear` | Sega Game Gear | `gamegear` | 21 | 20, gb, 4, gba, 5, gbc, 41 | — |
| `gb` | Nintendo Game Boy | `gb` | 9 | — | 10, gbc, 11, gba, 12, nds, 44 |
| `gba` | Nintendo Game Boy Advance | `gba` | 12 | — | — |
| `gbc` | Nintendo Game Boy Color | `gbc` | 10 | — | — |
| `gc` | Nintendo GameCube | `gc` | 13 | 2, j2me, 5018, mastersystem, 35 | — |
| `gmaster` | Hartung Game Master | `gmaster` | — | — | — |
| `gx4000` | Amstrad GX4000 | `gx4000` | — | — | — |
| `intellivision` | Mattel Electronics Intellivision | `intellivision` | — | — | 30, odyssey2, 78, vectrex, 37 |
| `j2me` | Java 2 Micro Edition (J2ME) | `j2me` | — | — | — |
| `lcdgames` | LCD Handheld Games | `lcdgames` | — | — | — |
| `love` | ChaiLove Game Engine | `chailove` | — | — | — |
| `lowresnx` | LowRes NX Fantasy Console | `lowresnx` | — | — | — |
| `lutro` | Lutro Game Engine | `lutro` | — | — | — |
| `macintosh` | Apple Macintosh | `macintosh` | — | — | — |
| `mastersystem` | Sega Mark III; Sega Master System | `mark3`, `mastersystem` | 2 | — | — |
| `megadrive` | Sega Genesis; Sega Mega Drive | `genesis`, `megadrive`, `megadrivejp` | 1 | 18, 36, msx, 4929, n64, 3 | 16, mastersystem, 26, saturn, 23 |
| `megaduck` | Creatronic Mega Duck | `megaduck` | — | — | — |
| `mess` | Multi Emulator Super System | `mess` | — | — | — |
| `moto` | Thomson MO/TO Series; Thomson TO8 | `moto`, `to8` | — | — | — |
| `msx` | MSX; MSX1 | `msx`, `msx1` | — | — | — |
| `msx2` | MSX2 | `msx2` | — | — | — |
| `msxturbor` | MSX Turbo R | `msxturbor` | — | — | — |
| `mugen` | M.U.G.E.N Game Engine | `mugen` | — | — | — |
| `n64` | Nintendo 64; Nintendo 64DD | `n64`, `n64dd` | 14 | — | — |
| `naomi` | Sega NAOMI | `naomi` | — | — | — |
| `naomi2` | Sega NAOMI 2 | `naomi2` | — | — | — |
| `naomigd` | Sega NAOMI GD-ROM | `naomigd` | — | — | — |
| `nds` | Nintendo DS | `nds` | 15 | 8, neogeo, 24, neogeocd, 4956 | — |
| `neogeo` | SNK Neo Geo | `neogeo` | 142 | — | 36, neogeocd, 54, pcengine, 40 |
| `neogeocd` | SNK Neo Geo CD | `neogeocd`, `neogeocdjp` | — | — | — |
| `nes` | Nintendo Family Computer; Nintendo Entertainment System | `famicom`, `nes` | 3 | — | 22, snes, 15, n64, 9, gc, 14 |
| `ngage` | Nokia N-Gage; Symbian | `ngage`, `symbian` | — | — | — |
| `ngp` | SNK Neo Geo Pocket | `ngp` | — | 4922, ngpc, 4923, nes, 7 | 52, ngpc, 53, msx, 57 |
| `ngpc` | SNK Neo Geo Pocket Color | `ngpc` | — | — | — |
| `odyssey2` | Magnavox Odyssey 2; Philips Videopac G7000 | `odyssey2`, `videopac` | — | 4927, pcengine, 34, pcenginecd, 4955 | — |
| `openbor` | OpenBOR Game Engine | `openbor` | — | — | — |
| `oric` | Tangerine Computer Systems Oric | `oric` | — | — | — |
| `palm` | Palm OS | `palm` | — | — | — |
| `pc` | Doom; Lutris Open Gaming Platform; IBM PC; Ports; Quake | `doom`, `lutris`, `pc`, `ports`, `quake` | — | — | — |
| `pc88` | NEC PC-8800 Series | `pc88` | — | — | — |
| `pc98` | NEC PC-9800 Series | `pc98` | — | — | — |
| `pcengine` | NEC PC Engine; NEC TurboGrafx-16 | `pcengine`, `tg16` | 31 | — | — |
| `pcenginecd` | NEC PC Engine CD; NEC TurboGrafx-CD | `pcenginecd`, `tg-cd` | — | — | 45, wonderswan, 48, wonderswancolor, 49 |
| `pcfx` | NEC PC-FX | `pcfx` | — | — | — |
| `pico8` | PICO-8 Fantasy Console | `pico8` | — | — | — |
| `plus4` | Commodore Plus/4 | `plus4` | — | — | — |
| `pokemonmini` | Nintendo Pokémon Mini | `pokemini` | — | — | — |
| `prboom` | — | — | — | — | — |
| `ps2` | Sony PlayStation 2 | `ps2` | 58 | 11, ps3, 12, ps4, 4919, psp, 13 | — |
| `ps3` | Sony PlayStation 3 | `ps3` | — | — | — |
| `ps4` | Sony PlayStation 4 | `ps4` | — | — | — |
| `psp` | Sony PlayStation Portable | `psp` | 61 | — | 46, psvita, 105, xbox, 13, xbox360, 69 |
| `pspminis` | — | — | — | — | — |
| `psvita` | Sony PlayStation Vita | `psvita` | — | 39, psx, 10, pokemonmini, 4957 | — |
| `psx` | Sony PlayStation | `psx` | 57 | — | 6, ps2, 7, ps3, 81, ps4, 141 |
| `pv1000` | Casio PV-1000 | `pv1000` | — | — | — |
| `samcoupe` | MGT SAM Coupé | `samcoupe` | — | — | — |
| `satellaview` | Nintendo Satellaview | `satellaview` | — | — | — |
| `saturn` | Sega Saturn | `saturn`, `saturnjp` | — | 17, scummvm, 1, segacd, 21 | — |
| `scummvm` | ScummVM Game Engine | `scummvm` | — | — | — |
| `scv` | Epoch Super Cassette Vision | `scv` | — | — | — |
| `segacd` | Sega Mega-CD; Sega CD | `megacd`, `megacdjp`, `segacd` | — | — | — |
| `sg-1000` | Othello Multivision; Sega SG-1000 | `multivision`, `sg-1000` | — | — | — |
| `sgb` | Nintendo Super Game Boy | `sgb` | — | — | — |
| `snes` | Nintendo SFC (Super Famicom); Nintendo SNES (Super Nintendo) | `sfc`, `snes`, `snesna` | 4 | 6, switch, 4971, 32x, 33 | — |
| `solarus` | Solarus Game Engine | `solarus` | — | — | — |
| `spectravideo` | Spectravideo | `spectravideo` | — | — | — |
| `steam` | Valve Steam | `steam` | — | — | — |
| `sufami` | Bandai SuFami Turbo | `sufami` | — | — | — |
| `supergrafx` | NEC SuperGrafx | `supergrafx` | — | — | — |
| `supervision` | Watara Supervision | `supervision` | — | — | — |
| `supracan` | Funtech Super A'Can | `supracan` | — | — | — |
| `switch` | Nintendo Switch | `switch` | 225 | — | — |
| `ti99` | Texas Instruments TI-99 | `ti99` | — | — | — |
| `tic80` | TIC-80 Fantasy Computer | `tic80` | — | — | — |
| `trs-80` | Tandy TRS-80 | `trs-80` | — | — | — |
| `uzebox` | Uzebox Open Source Console | `uzebox` | — | — | — |
| `vectrex` | GCE Vectrex | `vectrex` | — | — | — |
| `vic20` | Commodore VIC-20 | `vic20` | — | 4945, vectrex, 4939, virtualboy, 4918 | 43, cdimono1, 73, colecovision, 29 |
| `vircon32` | Vircon32 Virtual Console | `vircon32` | — | — | — |
| `virtualboy` | Nintendo Virtual Boy | `virtualboy` | — | — | — |
| `vpinball` | Visual Pinball | `vpinball` | — | — | — |
| `vsmile` | VTech V.Smile | `vsmile` | — | — | — |
| `wasm4` | WASM-4 Fantasy Console | `wasm4` | — | — | — |
| `wii` | Nintendo Wii | `wii` | 16 | 9, wiiu, 38, wonderswan, 4925 | 82, wiiu, 132, switch, 203 |
| `wiiu` | Nintendo Wii U | `wiiu` | — | — | — |
| `windows` | Adventure Game Studio Game Engine; Desktop Applications; Emulators; Epic Games Store; Kodi Home Theatre Software; Microsoft Windows; Microsoft Windows 9x | `ags`, `desktop`, `emulators`, `epic`, `kodi`, `windows`, `windows9x` | — | — | — |
| `windows3x` | Microsoft Windows 3.x | `windows3x` | — | — | — |
| `wonderswan` | Bandai WonderSwan | `wonderswan` | — | — | — |
| `wonderswancolor` | Bandai WonderSwan Color | `wonderswancolor` | — | 4926, xbox, 14, xbox360, 15 | — |
| `x1` | Sharp X1 | `x1` | — | — | — |
| `x68000` | Sharp X68000 | `x68000` | — | — | — |
| `xbox` | Microsoft Xbox | `xbox` | — | — | — |
| `xbox360` | Microsoft Xbox 360 | `xbox360` | — | — | — |
| `xboxone` | Microsoft Xbox One | `xboxone` | — | — | — |
| `zmachine` | Infocom Z-machine | `zmachine` | — | — | — |
| `zx81` | Sinclair ZX81 | `zx81` | — | — | — |
| `zxnext` | Sinclair ZX Spectrum Next | `zxnext` | — | — | — |
| `zxspectrum` | Sinclair ZX Spectrum | `zxspectrum` | — | 4913 | 41, dos, 2, j2me, 64 |

## 4. GMM 平台定义与扩展名

GMM 以 `PlatformDefinition.cs` 的 built-in 平台为基础，再由 ES-DE snapshot 扩展：
- 合并同一 canonical ID 下各 ES-DE 目录的 ROM 扩展名；
- 若 canonical ID 已存在，扩展名并入既有定义；
- 若 canonical ID 尚不存在，则按该组 ES-DE 完整名称创建平台定义。

因此，ES-DE 目录数、ES-DE tag 数、GMM canonical ID 数并不相等。内置平台也可能包含 ES-DE snapshot 未直接提供的定义。

## 5. 用户常用平台别名

以下为 `EsDeSystemCatalog.UserAliases` 中明确配置的输入别名：

| 输入别名 | GMM canonical ID |
|---|---|
| `FC`、`famicom` | `nes` |
| `SFC`、`SuperFamicom` | `snes` |
| `MD`、`Genesis` | `megadrive` |
| `N3DS` | `3ds` |
| `PS`、`PS1` | `psx` |
| `PSV` | `psvita` |
| `TG16` | `pcengine` |
| `TG-CD` | `pcenginecd` |

ES-DE 目录名本身也可用于解析；共享 tag 只有在唯一对应一个 canonical ID 时才允许作为 tag fallback。

## 6. 各资料源映射规则

### ScreenScraper
- 静态 ID 以第 2、3 节表格为准。
- 其他平台可利用 GMM 显示名、ES-DE 目录名、完整名称、唯一 tag 及资料源专用别名，与运行时 ScreenScraper 系统清单进行名称匹配；只有唯一匹配才采用。
- 通用街机 `arcade` 保留既有系统 ID `75`。混合街机目录继续使用原有单系统查询顺序（Hash 优先、文件名 fallback），不对所有街机硬件系统进行 fan-out 请求。

### TheGamesDB
- 静态 ID 以表格为准；一个 canonical ID 对应多个 ID 时全部列出。
- 另有专用平台名称别名，并与 ES-DE 目录名/完整名称一起用于安全匹配。
- 未列出的 ID 不应自行推断。

### MobyGames
- 静态 ID 以表格为准，并另有专用名称别名。
- 无静态 ID 的平台不能根据其他资料源 ID 推导。

### IGDB
- 当前映射代码配置平台名称别名（包括 ES-DE 目录名/完整名称），不是 GMM 自行维护的 IGDB 数字 ID 表。
- 实际平台解析应以 IGDB 返回数据和唯一名称匹配为准；本文不臆造 IGDB ID。

### LaunchBox
- 使用 ES-DE 名称/目录名及 LaunchBox 专用别名。
- 平台名称需与 LaunchBox 本地数据库中实际存在的 `Games.Platform` 名称匹配；优先采用唯一匹配，不假定数据库平台名称。

### ArcadeDB
- 仅对通用 `arcade` 平台开放，不把所有 ES-DE 街机硬件目录自动当成 ArcadeDB 独立平台 ID。

### GameTDB
- 仅对代码明确支持的 Nintendo 平台开放：`nds`、`3ds`、`wii`、`gc`。

### GitHub Raw
- 可用性依据 GMM 当前映射的 Libretro thumbnail repositories 检查；不能仅因某个平台存在于 ES-DE 清单，就推断一定有对应仓库。

### SteamGridDB、Steam、GOG
- 采用标题检索策略，不向这些标题型资料源传入臆造的平台数字 ID。
- Steam/GOG 的平台适用范围仍按代码中的 PC 平台限制处理。

## 7. 街机与易混淆平台说明

- `arcade` 是通用街机 canonical ID；`mame`、`fbneo`、`fba`、`cps1`、`cps2`、`cps3`、`model2`、`model3`、`stv`、`triforce`、`type-x` 等 ES-DE 目录可能共享 `arcade` tag，但不因此变成同一个硬件系统。
- `naomi`、`naomi2`、`naomigd`、`atomiswave` 分别保留独立 canonical ID；不可因为 ES-DE tag 为 `arcade` 而合并。
- `famicom` → `nes`，`sfc` → `snes`，`genesis` → `megadrive`，`n3ds` → `3ds`。
- `megacd` / `megacdjp` → `segacd`；`sega32x` / `sega32xjp` / `sega32xna` → `32x`。
- `mark3` → `mastersystem`；`tg16` → `pcengine`；`tg-cd` → `pcenginecd`。
- `symbian` → `ngage`；`windows9x` → `windows`；`videopac` → `odyssey2`。

## 8. 数据来源与维护

- ES-DE snapshot：`src/GameMetadataManager/Resources/EsDeSystems.json`。
- canonical ID、目录别名和 tag 唯一性规则：`src/GameMetadataManager/Domain/EsDeSystemCatalog.cs`。
- GMM built-in 平台定义及扩展名合并：`src/GameMetadataManager/Domain/PlatformDefinition.cs`。
- ScreenScraper、TheGamesDB、MobyGames 静态 ID 与资料源名称别名：`src/GameMetadataManager/Services/ProviderPlatformMappings.cs`。
- ScreenScraper 运行时 union 及唯一名称回退：`src/GameMetadataManager/Services/UnifiedPlatformDatabase.cs`。

ES-DE snapshot 中记录的交叉核对来源：
- [RetroDECK ES-DE Windows systems configuration](https://github.com/RetroDECK/ES-DE/blob/retrodeck-main/resources/systems/windows/es_systems.xml)
- [NitroPie ES-DE Windows systems configuration](https://github.com/nitropie/emulationstation-de/blob/master/resources/systems/windows/es_systems.xml)

**维护要求：** 修改平台目录、tag、canonical ID、资料源 ID 或资料源别名时，应同步更新本文，并确认共享 tag、区域目录和街机硬件目录没有被错误合并。尚未验证的资料源映射应保持空白，不填写猜测值。
