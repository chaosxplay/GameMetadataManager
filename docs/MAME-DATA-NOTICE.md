# MAME machine-name data

GMM embeds a compact lookup index generated from the official MAME 0.289
full driver information XML archive (`mame0289lx.zip`).

- Upstream project: https://www.mamedev.org/
- Official release and source archive: https://github.com/mamedev/mame/releases/tag/mame0289
- Official command documentation for `-listxml`: https://docs.mamedev.org/commandline/commandline-all.html
- Source archive asset SHA-256: `d5d8f40223aef8afddbb846c003402d4e348d07d3a867e6686267895ddbd2817`

The embedded data contains MAME machine short names, descriptions, clone/ROM
parent relationships, and machine flags. It is generated during the GMM CI build
from the official release archive and compiled into the application assembly.
GMM does not download this index or contact MAME when the user runs the program.

The MAME project is distributed under GPL-2.0, with individual files carrying
their respective license notices. This generated metadata index contains
machine identifiers and descriptive metadata only; no MAME emulator code,
ROM images, artwork, or other game assets are included. MAME is a registered
trademark of its respective owner; GMM is an independent metadata manager and
is not affiliated with or endorsed by the MAME project.
