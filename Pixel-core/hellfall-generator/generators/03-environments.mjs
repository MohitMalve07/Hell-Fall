// @ts-check
// Batch 03: Complete Environment Asset Library for ALL FOUR BIOMES
// (Forgotten Caverns, Magma Depths, Frozen Abyss, Ancient Ruins).
// Generates per biome:
//   - Standard, Themed, Floating, and Dangerous modular platforms (16x8 / 32x12 / 16x12)
//   - 64x64 (4x4 of 16x16) modular Wall & Terrain Tileset
//   - 3-layer seamless vertically-tiling 180x320 Parallax Backgrounds (Far BG, Mid BG, FG Overlay)
//   - 4 Biome decorative & selective-illumination props (torches, glowing mushrooms, lava falls, ice crystals, glyphs, etc.)

import { createSpriteBuf, packGrid, writeAsset, writeStrip, periodicNoise2D, periodicNoiseX, INK, RAMPS } from '../lib/canvas.mjs';
import { BIOMES, BIOME_LIST, PURE_WHITE } from '../lib/palettes.mjs';

/** Simple deterministic integer hash for rock/brick micro-detail */
function h2(x, y, seed = 1) {
  let n = Math.imul(x | 0, 374761393) ^ Math.imul(y | 0, 668265263) ^ Math.imul(seed | 0, 1442695041);
  n = Math.imul(n ^ (n >>> 13), 1274126177);
  return ((n ^ (n >>> 16)) >>> 0) / 4294967295;
}

// ---- 1. MODULAR PLATFORMS (48x8 3-slice = 3x 16x8 tiles; 32x12 floating; 48x12 dangerous) ------

/**
 * Biome-faithful lifted foreground platform ramps so small 2-tile platforms maintain crisp
 * figure-ground separation over dark stone arches and bright magma/frost accents while
 * preserving each biome's exact Art Bible §3 hue identity.
 * [darkShadow, bodyDark, bodyMid, bodyLit, topBevel, topHighlight]
 */
function getPlatformStoneRamp(b) {
  switch (b.prefix) {
    case 'Magma':
      // Lit warm volcanic basalt/sandstone so platforms pop over dark red-brown caves & lava veins
      return [0x261513, 0x4E2D26, 0x7A4B3E, 0xA86D58, 0xD9A286, 0xF5D2BA];
    case 'Frozen':
      // Crisp frost-lit blue slate with glacial white-cyan rim
      return [0x132240, 0x294470, 0x456D9E, 0x6D9BC9, 0xA8D7F2, 0xEBF9FF];
    case 'Ruins':
      // Warm carved lilac-grey temple stone with bright pale-stone top bevel
      return [0x211933, 0x423A57, 0x675E7D, 0x9187A8, 0xC4BAD9, 0xECE5FA];
    default: // ForgottenCaverns
      // Crisp cool cavern slate lifted clearly above dark navy arches
      return [0x18213D, 0x353B5E, 0x575D82, 0x7E85AD, 0xB4BCE0, 0xE2E8FA];
  }
}

function buildStandardPlatform(b, seed) {
  const s = createSpriteBuf(48, 8);
  const ps = getPlatformStoneRamp(b); // 0..5 dark -> bright highlight
  for (let y = 0; y < 8; y++) {
    for (let x = 0; x < 48; x++) {
      // Chamfer outer corners of left cap (x=0) and right cap (x=47)
      if ((x === 0 || x === 47) && (y === 0 || y === 7)) continue;
      if ((x === 1 || x === 46) && y === 7) continue;

      // Periodic X inside center tile (16..31) so middle tile wraps with zero seam (offset mortar away from x=16)
      const px = x >= 16 && x < 32 ? ((x - 16) % 16) : x;
      const brickBreak = ((px + 2 + (y >= 4 ? 4 : 0)) % 8) === 0;
      const n = periodicNoiseX(px * 0.35, y * 0.5, 16, seed);

      let col;
      if (x === 0 || x === 47) {
        // Crisp 1px dark outer silhouette border on left/right platform ends
        col = INK;
      } else if (y === 7) {
        // Crisp 1px dark bottom outline separating platform cleanly from any background layer
        col = INK;
      } else if (y === 0) {
        // Unmistakable bright walkable top edge (inset highlight + subtle stone notch rhythm)
        col = (x === 1 || x === 46) ? ps[5] : (((px + 2) % 8 === 0) ? ps[4] : ps[5]);
      } else if (y === 1) {
        // Strong 2nd-row lit top bevel for instant readability on small 2-tile platforms
        col = (x === 1 || x === 46) ? ps[4] : (brickBreak ? ps[3] : ps[4]);
      } else if (y === 6) {
        // Dark shaded stone underside just above ink border
        col = (x === 1 || x === 46) ? ps[1] : ps[0];
      } else if (x === 1 || x === 46) {
        // Bright beveled vertical end-cap rim so exact landing edges read clearly while falling
        col = y <= 3 ? ps[4] : ps[3];
      } else {
        // Sculpted masonry blocks with clear mortar joints
        if (brickBreak || y === 4) col = ps[1];
        else col = n > 0.60 ? ps[3] : n < 0.24 ? ps[1] : ps[2];
      }
      s.px(x, y, col);
    }
  }
  return s.toImage();
}

function buildThemedPlatform(b, seed) {
  const s = createSpriteBuf(48, 8);
  const ps = getPlatformStoneRamp(b);
  const ac = b.accent;
  const gl = b.glow;

  for (let y = 0; y < 8; y++) {
    for (let x = 0; x < 48; x++) {
      if ((x === 0 || x === 47) && (y === 0 || y === 7)) continue;
      if ((x === 1 || x === 46) && y === 7) continue;
      const px = x >= 16 && x < 32 ? ((x - 16) % 16) : x;
      const n = periodicNoiseX(px * 0.4, y * 0.6, 16, seed + 17);

      // Crisp dark ink outer left/right border across all biomes
      if (x === 0 || x === 47) {
        s.px(x, y, INK);
        continue;
      }

      if (b.prefix === 'Cavern') {
        // Sunlit bioluminescent moss-draped stone
        const drape = 2 + Math.floor(periodicNoiseX(px * 0.55, 0, 16, seed + 5) * 2.2);
        if (y === 7) {
          s.px(x, y, INK);
        } else if (y === 0) {
          s.px(x, y, n > 0.42 ? ac[4] : 0xE2F7C4);
        } else if (y === 1) {
          s.px(x, y, (x === 1 || x === 46) ? ac[4] : ac[3]);
        } else if (y <= drape) {
          s.px(x, y, y === drape ? ac[1] : ac[2]);
        } else if (y === 6) {
          s.px(x, y, ps[0]);
        } else if (x === 1 || x === 46) {
          s.px(x, y, ps[3]);
        } else {
          const joint = ((px + 3) % 8 === 0) || y === 5;
          s.px(x, y, joint ? ps[1] : (n > 0.58 ? ps[3] : ps[2]));
        }
        // Subtle glowing cyan spore beads along moss edge
        if (y === 2 && px % 8 === 4) s.px(x, y, gl[4]);
      } else if (b.prefix === 'Magma') {
        // Warm rim-lit basalt with bright glowing ember fissures
        const crack = ((px + y * 2) % 16 === 6) || (y === 4 && (px % 8 >= 2 && px % 8 <= 5));
        if (y === 7) {
          s.px(x, y, INK);
        } else if (y === 0) {
          s.px(x, y, (px % 8 === 3) ? ac[4] : 0xFFCE9E);
        } else if (y === 1) {
          s.px(x, y, (x === 1 || x === 46) ? ac[3] : ps[4]);
        } else if (crack && y >= 2 && y <= 5) {
          s.px(x, y, y === 4 ? ac[4] : ac[3]);
        } else if (y === 6) {
          s.px(x, y, ps[0]);
        } else if (x === 1 || x === 46) {
          s.px(x, y, ac[2]);
        } else {
          s.px(x, y, n > 0.58 ? ps[2] : ps[1]);
        }
      } else if (b.prefix === 'Frozen') {
        // Glossy slippery glacial ice platform with crisp dark underside/side silhouette
        const diagSheen = ((px + y * 2) % 8) === 1;
        if (y === 0) s.px(x, y, PURE_WHITE);
        else if (y === 1) s.px(x, y, diagSheen ? PURE_WHITE : ac[4]);
        else if (y <= 4) s.px(x, y, (x === 1 || x === 46) ? ac[4] : (diagSheen ? ac[4] : ac[3]));
        else if (y === 5) s.px(x, y, (px % 4 === 0) ? ac[2] : ac[1]);
        else if (y === 6) s.px(x, y, (px % 4 === 1 || px % 4 === 2) ? ac[0] : INK);
        else {
          // Jagged dark-outlined icicle tips along bottom row
          if (px % 4 === 1 || px % 4 === 2) s.px(x, y, INK);
        }
      } else {
        // Ancient Ruins: bright antique-gold top bevel with crisp glowing turquoise glyph band
        const glyph = y === 3 && (px % 4 === 1 || px % 4 === 2);
        if (y === 7) s.px(x, y, INK);
        else if (y === 0) s.px(x, y, ac[4]);
        else if (y === 1) s.px(x, y, (x === 1 || x === 46) ? ac[4] : ac[3]);
        else if (glyph) s.px(x, y, px % 8 === 1 ? gl[4] : gl[3]);
        else if (y === 6) s.px(x, y, ps[0]);
        else if (x === 1 || x === 46) s.px(x, y, ac[3]);
        else s.px(x, y, px % 8 === 0 ? ps[1] : (y === 4 ? ps[3] : ps[2]));
      }
    }
  }
  return s.toImage();
}

function buildFloatingPlatform(b, seed) {
  const s = createSpriteBuf(32, 12);
  const ps = getPlatformStoneRamp(b);
  const ac = b.accent;
  const gl = b.glow;

  // Compact 32x12 floating island with bold 2px bright walkable ledge at y=0..1 and full ink silhouette
  for (let x = 1; x < 31; x++) {
    const t = Math.abs((x - 15.5) / 15.5); // 0 at center, 1 at ends
    const depth = Math.max(4, Math.round(10.4 - t * t * 6.4 + (h2(x, 3, seed) - 0.5) * 1.1));
    for (let y = 0; y < Math.min(11, depth); y++) {
      // Chamfer top outer corners at x=1, x=30
      if ((x === 1 || x === 30) && y === 0) continue;
      let col;
      if (y === 0) {
        col = b.prefix === 'Frozen' ? PURE_WHITE
            : b.prefix === 'Cavern' ? 0xE2F7C4
            : b.prefix === 'Ruins'  ? ac[4]
            : ps[5];
      } else if (y === 1) {
        col = b.prefix === 'Frozen' ? ac[4]
            : b.prefix === 'Cavern' ? ac[3]
            : b.prefix === 'Ruins'  ? ac[3]
            : ps[4];
      } else if (y === 2) {
        col = (x <= 3 || x >= 28) ? ps[4] : ps[3];
      } else if (y >= depth - 2) {
        col = ps[0];
      } else {
        col = h2(x, y, seed) > 0.55 ? ps[3] : ps[2];
      }
      s.px(x, y, col);
    }
  }
  // Complete crisp 1px dark ink outline on sides and tapered bottom so small islands never fade into BG
  s.outline(INK, { sides: 'bottom' });
  // Ensure side outer edges x=0 and x=31 have clean ink border along deck rim
  s.px(0, 1, INK); s.px(0, 2, INK); s.px(0, 3, INK);
  s.px(31, 1, INK); s.px(31, 2, INK); s.px(31, 3, INK);

  // Crisp glowing levitation rune / crystal core centered in underside with 1px dark bezel
  s.rect(13, 4, 6, 5, INK);
  s.rect(14, 5, 4, 3, gl[3]);
  s.rect(15, 5, 2, 2, gl[4]);
  s.px(15, 5, PURE_WHITE);
  return s.toImage();
}

function buildDangerousPlatform(b, seed) {
  const s = createSpriteBuf(48, 12);
  const st = RAMPS.STEEL;
  const dm = RAMPS.DARK_METAL;
  const hr = RAMPS.HAZARD_RED;
  const gd = RAMPS.GOLD;
  const ps = getPlatformStoneRamp(b);

  // Rows 0..3: High-contrast crimson danger teeth with pure-white tips & dark ink bases
  for (let x = 1; x < 47; x++) {
    const px = x >= 16 && x < 32 ? ((x - 16) % 16) : x;
    const tooth = px % 4;
    if (tooth === 1) {
      s.px(x, 0, PURE_WHITE);
      s.px(x, 1, hr[4]);
      s.px(x, 2, hr[3]);
      s.px(x, 3, hr[2]);
    } else if (tooth === 2) {
      s.px(x, 1, hr[3]);
      s.px(x, 2, hr[3]);
      s.px(x, 3, hr[1]);
    } else {
      s.px(x, 3, INK);
    }
  }

  // Rows 4..11: Heavy iron hazard deck with bright steel top rail, red/gold caution stripes & crisp ink border
  for (let y = 4; y < 12; y++) {
    for (let x = 0; x < 48; x++) {
      if ((x === 0 || x === 47) && (y === 4 || y === 11)) continue;
      if ((x === 1 || x === 46) && y === 11) continue;
      const px = x >= 16 && x < 32 ? ((x - 16) % 16) : x;

      if (x === 0 || x === 47 || y === 11) {
        s.px(x, y, INK);
      } else if (y === 4) {
        // Bright steel rail + vivid red end-cap warning beacons
        s.px(x, y, (x <= 3 || x >= 44) ? hr[4] : st[4]);
      } else if (y === 5) {
        s.px(x, y, (x <= 3 || x >= 44) ? hr[3] : st[3]);
      } else if (y >= 6 && y <= 8) {
        // Unmistakable diagonal hazard-red + caution-gold stripe pattern over dark iron
        const phase = (px + y) % 8;
        if (x === 1 || x === 46) s.px(x, y, hr[3]);
        else if (phase === 0) s.px(x, y, gd[3]);
        else if (phase === 1 || phase === 2) s.px(x, y, hr[3]);
        else if (phase === 3) s.px(x, y, hr[2]);
        else s.px(x, y, dm[1]);
      } else if (y === 10) {
        s.px(x, y, dm[0]);
      } else {
        s.px(x, y, (px % 4 === 0) ? st[2] : (h2(px, y, seed) > 0.55 ? ps[2] : dm[2]));
      }
    }
  }
  return s.toImage();
}

// ---- 2. MODULAR 64x64 (4x4 of 16x16) WALL & TERRAIN TILESET ------------------------------------

function buildWallTileset(b, seed) {
  const st = b.stone;
  const ac = b.accent;
  const gl = b.glow;

  /** Generate one 16x16 tile with specified exposed edges */
  function makeTile({ top = false, bot = false, left = false, right = false, variant = 'solid' }) {
    const t = createSpriteBuf(16, 16);
    for (let y = 0; y < 16; y++) {
      for (let x = 0; x < 16; x++) {
        // Trim rounded outer corners where two exposed edges meet
        if (top && left && x === 0 && y === 0) continue;
        if (top && right && x === 15 && y === 0) continue;
        if (bot && left && x === 0 && y === 15) continue;
        if (bot && right && x === 15 && y === 15) continue;

        // Fully 2D periodic 16x16 stone brick/rock noise so every interior seam is invisible!
        const n1 = periodicNoiseX(x * 0.25, y * 0.25, 16, seed);
        const n2 = periodicNoise2D(x * 0.25, y * 0.25, 16, seed + 3);
        const n = (n1 + n2) * 0.5;
        const row = (y >> 3);
        const mortarX = ((x + row * 8) % 8) === 0;
        const mortarY = (y % 8) === 0;

        let col = (mortarX || mortarY) ? st[1] : (n > 0.62 ? st[3] : n < 0.28 ? st[1] : st[2]);

        // Variant overlays
        if (variant === 'cracked') {
          if ((x === y && x >= 3 && x <= 12) || (x + y === 15 && x >= 5 && x <= 11)) col = st[0];
        } else if (variant === 'ore') {
          const dist = Math.hypot(x - 7.5, y - 7.5);
          if (dist < 4.5 && ((x + y * 2) % 3 === 0)) col = gl[3];
          if (dist < 2.2) col = gl[4];
        }

        // Exposed edge bevels & biome surface detail
        if (top && y <= 2) {
          if (y === 0) col = b.prefix === 'Cavern' ? ac[3] : b.prefix === 'Frozen' ? ac[4] : st[4];
          else if (y === 1) col = b.prefix === 'Cavern' ? ac[2] : b.prefix === 'Frozen' ? ac[3] : st[3];
          else if (b.prefix === 'Cavern' && (x % 3 !== 0)) col = ac[1];
        }
        if (bot && y >= 14) col = y === 15 ? st[0] : st[1];
        if (left && x <= 2) {
          if (x === 0) col = st[4];
          else if (x === 1) col = st[3];
          if (variant === 'alt' && x <= 2 && (y % 5 < 2)) col = ac[2];
        }
        if (right && x >= 13) {
          if (x === 15) col = st[0];
          else if (x === 14) col = st[1];
          if (variant === 'alt' && x >= 13 && ((y + 2) % 5 < 2)) col = ac[2];
        }
        t.px(x, y, col);
      }
    }
    return t.toImage();
  }

  const tiles = [
    // Row 0: Top-Left, Top, Top-Right, Pillar Cap
    makeTile({ top: true, left: true }),
    makeTile({ top: true }),
    makeTile({ top: true, right: true }),
    makeTile({ top: true, left: true, right: true }),
    // Row 1: Left Wall, Solid Fill, Right Wall, Pillar Mid
    makeTile({ left: true }),
    makeTile({}),
    makeTile({ right: true }),
    makeTile({ left: true, right: true }),
    // Row 2: Bot-Left, Bottom Ceiling, Bot-Right, Pillar Base
    makeTile({ bot: true, left: true }),
    makeTile({ bot: true }),
    makeTile({ bot: true, right: true }),
    makeTile({ bot: true, left: true, right: true }),
    // Row 3: Cracked Solid, Glowing Ore/Vein Solid, Left Wall Alt, Right Wall Alt
    makeTile({ variant: 'cracked' }),
    makeTile({ variant: 'ore' }),
    makeTile({ left: true, variant: 'alt' }),
    makeTile({ right: true, variant: 'alt' }),
  ];
  return packGrid(tiles, 4, 4, 16, 16);
}

// ---- 3. THREE-LAYER SEAMLESS VERTICAL PARALLAX BACKGROUNDS (180x320) ---------------------------

function buildParallaxFar(b, seed) {
  const W = 180, H = 320;
  const s = createSpriteBuf(W, H);
  const fh = b.farHaze;
  const c0 = b.bgDeep;
  const c1 = fh[0] ?? b.bgShadow;
  const c2 = fh[1] ?? b.stone[0];
  const c3 = fh[2] ?? b.stone[1];
  const glowDim = b.glow[1];
  const glowMid = b.glow[2];

  // Fill deep base with subtle vertical periodic strata & distant cavernous arches
  for (let y = 0; y < H; y++) {
    const nBand = periodicNoise2D(0.5, y / 28, Math.round(H / 28) || 12, seed);
    for (let x = 0; x < W; x++) {
      // Bayer 2x2 ordered dither for clean atmospheric bands (no noisy speckle)
      const bayer = ((x & 1) * 2 + (y & 1)) * 0.25;
      const distCenter = Math.abs(x - W / 2) / (W / 2); // 0 center chasm, 1 edges
      const strata = periodicNoise2D(x / 32, y / 32, 10, seed + 11);

      // Base deep chasm darkness
      let col = c0;
      if (distCenter + strata * 0.35 + nBand * 0.15 > 0.72 + bayer * 0.08) col = c1;
      if (distCenter + strata * 0.42 > 0.96 + bayer * 0.08) col = c2;

      // Distant background architecture silhouettes (seamless period 160 px -> 2 repeats per 320 px!)
      const py = y % 160;
      // Distant vertical subterranean columns at x=36..52 and x=128..144
      const inColL = x >= 34 && x <= 50;
      const inColR = x >= 130 && x <= 146;
      if (inColL || inColR) {
        col = (x === 34 || x === 130) ? c2 : c1;
        // Subtle recessed column ribs
        if ((py % 20) === 0) col = c0;
      }
      // Distant arched vault bridge spanning between columns every 160 px
      if (py >= 16 && py <= 52 && x >= 34 && x <= 146) {
        const dx = (x - 90) / 42;
        const archY = 52 - Math.sqrt(Math.max(0, 1 - dx * dx)) * 28;
        if (py < archY && py >= 18) {
          col = py < 22 ? c2 : c1;
        }
      }

      // Biome-specific far atmospheric detail (strictly low-contrast & seamlessly periodic over H=320!)
      if (b.prefix === 'Magma') {
        // Continuous seamless winding distant lava fissure deep behind the arches
        const centerX = 90 + Math.sin((y / H) * Math.PI * 2) * 16 + Math.cos((y / H) * Math.PI * 4) * 5;
        const vein = Math.abs(x - centerX);
        if (vein < 3.5 && col === c0) {
          col = vein < 1.1 ? b.accent[1] : vein < 2.2 ? b.atmo[2] : b.atmo[1];
        }
        // Secondary thinner volcanic fissure on far right chasm
        const cx2 = 114 + Math.cos((y / H) * Math.PI * 2) * 6;
        if (Math.abs(x - cx2) < 1.3 && col === c0) col = b.atmo[2];
      } else if (b.prefix === 'Frozen') {
        // Anchored glacial crystal stalactites hanging seamlessly from the vaulted arch soffits
        if (py >= 26 && py <= 64 && x >= 52 && x <= 128) {
          for (const [ix, baseOff, len] of [[62, 34, 16], [76, 28, 22], [90, 26, 26], [104, 28, 20], [118, 34, 14]]) {
            const dy = py - baseOff;
            if (dy >= 0 && dy < len) {
              const hw = (1 - dy / len) * 2.4;
              if (Math.abs(x - ix) <= hw && col === c0) col = Math.abs(x - ix) < hw * 0.45 ? c3 : c2;
            }
          }
        }
      } else if (b.prefix === 'Ruins') {
        // Distant recessed temple window niches with faint warm/turquoise glow
        if (py >= 72 && py <= 96 && ((x >= 40 && x <= 44) || (x >= 136 && x <= 140))) {
          col = (py >= 76 && py <= 90) ? glowDim : c0;
        }
      } else {
        // Forgotten Caverns: faint glowing mineral/crystal glints in far rock
        if ((x === 42 && py === 88) || (x === 138 && py === 124) || (x === 22 && py === 44) || (x === 158 && py === 140)) {
          col = glowMid;
        }
      }

      s.px(x, y, col);
    }
  }
  return s.toImage(b.bgDeep);
}

function buildParallaxMid(b, seed) {
  const W = 180, H = 320;
  const s = createSpriteBuf(W, H);
  const mh = b.midHaze;
  const c0 = mh[0] ?? b.stone[0];
  const c1 = mh[1] ?? b.stone[1];
  const c2 = mh[2] ?? b.stone[2];
  const c3 = mh[3] ?? b.stone[3];
  const ac = b.accent;
  const gl = b.glow;

  for (let y = 0; y < H; y++) {
    // Seamless vertical wall profiles on left & right (period H = 320)
    const ang1 = (y / H) * Math.PI * 2;
    const ang2 = (y / H) * Math.PI * 4;
    const ang3 = (y / H) * Math.PI * 8;
    const leftEdge = Math.round(22 + Math.sin(ang1 + seed) * 6 + Math.cos(ang2 + seed * 2) * 4 + Math.sin(ang3) * 2);
    const rightEdge = Math.round(W - 22 - Math.cos(ang1 + seed * 3) * 6 - Math.sin(ang2 + seed) * 4 - Math.cos(ang3) * 2);

    for (let x = 0; x < W; x++) {
      const inLeft = x < leftEdge;
      const inRight = x >= rightEdge;
      if (inLeft || inRight) {
        const distIn = inLeft ? (leftEdge - 1 - x) : (x - rightEdge);
        const n = periodicNoise2D(x / 10, y / 10, 32, seed + 23);
        let col = distIn === 0 ? c3 : distIn <= 2 ? c2 : n > 0.55 ? c2 : c1;
        if (distIn > 12) col = c0;
        // Horizontal rock strata / temple blocks
        if (b.prefix === 'Ruins' && (y % 16 === 0 || (x % 12 === 0 && distIn > 1))) col = c0;
        if (b.prefix === 'Frozen' && distIn <= 3 && ((x + y) % 9 === 0)) col = ac[2];
        if (b.prefix === 'Magma' && distIn >= 3 && distIn <= 6 && ((y % 40) >= 18 && (y % 40) <= 23)) col = ac[1];
        s.px(x, y, col);
      }
    }
  }

  // Midground architectural/organic details (period 160 so it tiles cleanly at 320!)
  for (let baseY of [0, 160]) {
    if (b.prefix === 'Cavern') {
      // Hanging moss vines from mid rock overhangs
      for (const [vx, vy, len] of [[28, 36, 26], [35, 42, 18], [148, 96, 30], [141, 102, 20]]) {
        for (let dy = 0; dy < len; dy++) {
          const yy = (baseY + vy + dy) % H;
          const sway = Math.round(Math.sin(dy * 0.3) * 1);
          s.px(vx + sway, yy, dy % 3 === 0 ? ac[1] : ac[2]);
          if (dy < len - 4) s.px(vx + sway + 1, yy, ac[0]);
        }
      }
      // Small mid-ground glowing cyan mushroom ledges
      for (const [mx, my] of [[24, 118], [154, 54]]) {
        const yy = (baseY + my) % H;
        s.rect(mx - 2, yy, 5, 2, gl[2]);
        s.hline(mx - 1, mx + 1, yy - 1, gl[3]);
        s.px(mx, yy + 2, c2);
      }
    } else if (b.prefix === 'Magma') {
      // Glowing magma fissures / narrow molten trickles on mid cliffs
      for (const [lx, ly, len] of [[25, 20, 44], [153, 88, 52]]) {
        for (let dy = 0; dy < len; dy++) {
          const yy = (baseY + ly + dy) % H;
          s.px(lx, yy, dy % 4 === 0 ? ac[3] : ac[2]);
          s.px(lx + 1, yy, ac[1]);
        }
      }
    } else if (b.prefix === 'Frozen') {
      // Hanging mid-ground icicle spires
      for (const [ix, iy, len] of [[28, 30, 22], [33, 32, 14], [149, 100, 24], [144, 102, 15]]) {
        for (let dy = 0; dy < len; dy++) {
          const yy = (baseY + iy + dy) % H;
          const w = dy < len * 0.4 ? 2 : 1;
          for (let dx = 0; dx < w; dx++) s.px(ix + dx, yy, dx === 0 ? ac[3] : ac[2]);
        }
      }
    } else {
      // Ancient Ruins: mid-ground broken stone lintels & hanging iron chains
      for (const [cx, cy, len] of [[32, 24, 38], [146, 90, 42]]) {
        for (let dy = 0; dy < len; dy++) {
          const yy = (baseY + cy + dy) % H;
          s.px(cx, yy, dy % 3 === 0 ? c3 : c1);
        }
      }
      // Faint recessed turquoise glyph marks on mid walls
      for (const [gx, gy] of [[14, 68], [164, 132]]) {
        const yy = (baseY + gy) % H;
        s.rect(gx, yy, 3, 5, gl[2]);
        s.px(gx + 1, yy + 2, gl[3]);
      }
    }
  }
  return s.toImage();
}

function buildParallaxFG(b, seed) {
  const W = 180, H = 320;
  const s = createSpriteBuf(W, H);
  // Foreground overlay: ultra-dark framing silhouettes strictly confined to outer 0..10 and 170..179 px
  // so gameplay visibility in the playable shaft is 100% unobstructed!
  const fgDark = INK;
  const fgRim = b.stone[0];
  const accent = b.accent[1];

  for (let y = 0; y < H; y++) {
    const a1 = (y / H) * Math.PI * 2;
    const a2 = (y / H) * Math.PI * 6;
    const wL = Math.max(2, Math.round(5 + Math.sin(a1 + seed) * 3 + Math.cos(a2) * 2));
    const wR = Math.max(2, Math.round(5 + Math.cos(a1 + seed * 2) * 3 + Math.sin(a2) * 2));
    for (let x = 0; x < wL; x++) s.px(x, y, x === wL - 1 ? fgRim : fgDark);
    for (let x = W - wR; x < W; x++) s.px(x, y, x === W - wR ? fgRim : fgDark);
  }
  // Subtle close atmospheric particles drifting along edges
  for (let i = 0; i < 14; i++) {
    const px = i % 2 === 0 ? 12 + (i * 7) % 18 : W - 14 - (i * 7) % 18;
    const py = (i * 23 + seed * 11) % H;
    s.px(px, py, i % 3 === 0 ? b.glow[2] : accent, 180);
  }
  return s.toImage();
}

// ---- 4. BIOME DECORATIVE & SELECTIVE-ILLUMINATION PROPS ----------------------------------------

function buildTorch(frame, bracketRamp, flameRamp) {
  const s = createSpriteBuf(16, 24);
  // Wall bracket & wooden/iron shaft
  s.rect(6, 13, 4, 9, bracketRamp[1]);
  s.vline(6, 13, 21, bracketRamp[2]);
  s.rect(5, 11, 6, 3, bracketRamp[2]);
  s.hline(5, 10, 11, bracketRamp[3]);
  // Flickering flame (4 frames)
  const fx = [0, 1, 0, -1][frame % 4];
  const fh = [0, 1, -1, 0][frame % 4];
  s.ellipse(8, 8.5, 3.2, 3.6 + fh * 0.3, flameRamp[2]);
  s.ellipse(8 + fx * 0.4, 7.5 - fh * 0.4, 2.2, 3.2, flameRamp[3]);
  s.rect(7 + fx, 3 - Math.max(0, fh), 2, 3, flameRamp[3]);
  s.ellipse(8, 9, 1.5, 1.8, flameRamp[4]);
  s.px(8, 8, PURE_WHITE);
  // Tiny rising spark
  s.px(8 - fx * 2, 1 + (frame % 2), flameRamp[4]);
  s.outline(INK, { sides: 'bottom' });
  return s;
}

function buildBiomeProps(manifest, b) {
  const dir = `Environments/${b.folder}`;

  if (b.prefix === 'Cavern') {
    // Glowing Mushrooms (16x16, 2f pulsing cyan)
    const mush = [0, 1].map((f) => {
      const s = createSpriteBuf(16, 16);
      const gl = b.glow;
      // Stems
      s.rect(5, 10, 2, 5, b.stone[3]);
      s.rect(10, 11, 2, 4, b.stone[2]);
      // Large cap
      s.ellipse(6, 8.5, 4.2, 2.6, f ? gl[3] : gl[2]);
      s.ellipse(5.5, 7.8, 2.8, 1.6, f ? gl[4] : gl[3]);
      s.px(4, 7, PURE_WHITE); s.px(8, 8, gl[4]);
      // Small cap
      s.ellipse(11, 10, 2.8, 1.8, f ? gl[3] : gl[2]);
      s.px(10, 9, gl[4]);
      s.outline(INK);
      return s;
    });
    writeStrip(manifest, {
      id: 'ENV_Cavern_GlowMushroom', relPath: `${dir}/ENV_Cavern_GlowMushroom.png`,
      category: 'Environment', biome: b.id, pivot: 'bottom_center',
      notes: 'Selective-illumination glowing cyan cavern mushroom cluster (2f, 16x16)',
    }, mush);

    // Cavern Wall Torch (16x24, 4f)
    writeStrip(manifest, {
      id: 'ENV_Cavern_Torch', relPath: `${dir}/ENV_Cavern_Torch.png`,
      category: 'Environment', biome: b.id, pivot: 'bottom_center',
      notes: 'Flickering cavern wall torch (4f, 16x24)',
    }, [0, 1, 2, 3].map((f) => buildTorch(f, RAMPS.DARK_METAL, RAMPS.FIRE_ORANGE)));

    // Hanging Vine (16x32)
    const vine = createSpriteBuf(16, 32);
    const ac = b.accent;
    for (let y = 0; y < 30; y++) {
      const x1 = 5 + Math.round(Math.sin(y * 0.25) * 1.5);
      const x2 = 11 + Math.round(Math.cos(y * 0.3) * 1.2);
      vine.px(x1, y, y % 3 === 0 ? ac[3] : ac[2]);
      vine.px(x1 + 1, y, ac[1]);
      if (y % 5 === 2) { vine.px(x1 - 1, y, ac[3]); vine.px(x1 - 2, y + 1, ac[2]); }
      if (y < 23) {
        vine.px(x2, y, ac[2]);
        if (y % 6 === 3) vine.px(x2 + 1, y, ac[3]);
      }
    }
    vine.outline(INK, { sides: 'shadow' });
    writeAsset(manifest, {
      id: 'ENV_Cavern_HangingVine', relPath: `${dir}/ENV_Cavern_HangingVine.png`,
      category: 'Environment', biome: b.id, pivot: 'top_center',
      notes: 'Hanging moss vine decoration (16x32)',
    }, vine.toImage());

    // Stalactite (16x24)
    const stal = createSpriteBuf(16, 24);
    for (let y = 0; y < 22; y++) {
      const hw = Math.max(0.5, (1 - y / 22) * 5.2);
      const x0 = Math.round(8 - hw), x1 = Math.round(8 + hw);
      for (let x = x0; x <= x1; x++) {
        stal.px(x, y, x === x0 ? b.stone[4] : x < 8 ? b.stone[3] : x === x1 ? b.stone[0] : b.stone[2]);
      }
    }
    stal.outline(INK);
    writeAsset(manifest, {
      id: 'ENV_Cavern_Stalactite', relPath: `${dir}/ENV_Cavern_Stalactite.png`,
      category: 'Environment', biome: b.id, pivot: 'top_center',
      notes: 'Ceiling stone stalactite formation (16x24)',
    }, stal.toImage());
  } else if (b.prefix === 'Magma') {
    // Seamless Vertical Lava Fall (16x32, 4f)
    const lavaFrames = [0, 1, 2, 3].map((f) => {
      const s = createSpriteBuf(16, 32);
      const ac = b.accent;
      const shift = f * 8;
      for (let y = 0; y < 32; y++) {
        const sy = (y - shift + 32) % 32;
        for (let x = 2; x < 14; x++) {
          const dist = Math.abs(x - 7.5);
          const wave = Math.sin((sy / 32) * Math.PI * 2 + x * 0.7) * 0.8;
          if (dist + wave > 5.5) continue;
          const streak = ((sy + x * 3) % 16) < 4;
          let col = dist > 4.2 ? ac[0] : dist > 3.0 ? ac[1] : dist > 1.6 ? ac[2] : ac[3];
          if (streak && dist < 3.0) col = ac[4];
          if (dist < 1.0 && (sy % 16) < 3) col = PURE_WHITE;
          s.px(x, y, col);
        }
      }
      return s;
    });
    writeStrip(manifest, {
      id: 'ENV_Magma_LavaFall', relPath: `${dir}/ENV_Magma_LavaFall.png`,
      category: 'Environment', biome: b.id, tileable: 'vertical',
      notes: 'Seamless vertically scrolling animated lava cascade (4f, 16x32)',
    }, lavaFrames);

    // Magma Brazier (16x24, 4f)
    const brFrames = [0, 1, 2, 3].map((f) => {
      const s = buildTorch(f, RAMPS.DARK_METAL, b.accent);
      s.rect(3, 12, 10, 4, RAMPS.DARK_METAL[2]);
      s.hline(4, 11, 12, RAMPS.DARK_METAL[4]);
      s.rect(5, 16, 6, 6, RAMPS.DARK_METAL[1]);
      s.rect(3, 21, 10, 2, RAMPS.DARK_METAL[2]);
      s.outline(INK);
      return s;
    });
    writeStrip(manifest, {
      id: 'ENV_Magma_Brazier', relPath: `${dir}/ENV_Magma_Brazier.png`,
      category: 'Environment', biome: b.id, pivot: 'bottom_center',
      notes: 'Blazing volcanic iron brazier (4f, 16x24)',
    }, brFrames);

    // Ember Vent (16x16, 3f)
    const ventFrames = [0, 1, 2].map((f) => {
      const s = createSpriteBuf(16, 16);
      s.rect(2, 10, 12, 5, b.stone[1]);
      s.hline(3, 12, 10, b.stone[3]);
      s.rect(5, 11, 6, 3, b.accent[2 + (f === 2 ? 1 : 0)]);
      s.rect(6, 11, 4, 2, b.accent[4]);
      // Rising sparks
      s.px(6, 8 - f * 2, b.accent[3]);
      s.px(9, 7 - ((f + 1) % 3) * 2, b.accent[4]);
      s.px(7, 5 - ((f + 2) % 3) * 2, b.accent[2]);
      s.outline(INK);
      return s;
    });
    writeStrip(manifest, {
      id: 'ENV_Magma_EmberVent', relPath: `${dir}/ENV_Magma_EmberVent.png`,
      category: 'Environment', biome: b.id, pivot: 'bottom_center',
      notes: 'Glowing volcanic floor ember vent (3f, 16x16)',
    }, ventFrames);

    // Obsidian Pillar (16x32)
    const pil = createSpriteBuf(16, 32);
    for (let y = 0; y < 32; y++) {
      for (let x = 3; x < 13; x++) {
        let col = x <= 4 ? b.stone[3] : x >= 11 ? b.stone[0] : b.stone[1];
        if ((y % 10 === 4) && x >= 5 && x <= 10) col = b.accent[2];
        if ((y % 10 === 4) && x >= 7 && x <= 8) col = b.accent[4];
        pil.px(x, y, col);
      }
    }
    pil.rect(2, 0, 12, 3, b.stone[3]);
    pil.rect(2, 29, 12, 3, b.stone[2]);
    writeAsset(manifest, {
      id: 'ENV_Magma_ObsidianPillar', relPath: `${dir}/ENV_Magma_ObsidianPillar.png`,
      category: 'Environment', biome: b.id,
      notes: 'Charred obsidian volcanic column with magma cracks (16x32)',
    }, pil.toImage());
  } else if (b.prefix === 'Frozen') {
    // Ice Crystal Cluster (16x24, 2f shimmer)
    const crysFrames = [0, 1].map((f) => {
      const s = createSpriteBuf(16, 24);
      const ac = b.accent;
      // Central tall crystal spire
      s.pb.poly([[5, 22], [8, 3], [11, 22]], ac[2]);
      s.pb.poly([[5, 22], [8, 3], [8, 22]], ac[3]);
      // Side shards
      s.pb.poly([[2, 22], [3, 10], [6, 22]], ac[2]);
      s.pb.poly([[10, 22], [13, 12], [14, 22]], ac[1]);
      // Specular glint shifting between frames
      s.vline(7, 6 + f * 3, 11 + f * 3, ac[4]);
      s.px(7, 5 + f * 3, PURE_WHITE);
      s.px(3, 12 + (1 - f) * 2, ac[4]);
      s.outline(INK);
      return s;
    });
    writeStrip(manifest, {
      id: 'ENV_Frozen_IceCrystal', relPath: `${dir}/ENV_Frozen_IceCrystal.png`,
      category: 'Environment', biome: b.id, pivot: 'bottom_center',
      notes: 'Shimmering pale-cyan ice crystal cluster (2f, 16x24)',
    }, crysFrames);

    // Frost Lantern (16x24, 3f)
    const lanFrames = [0, 1, 2].map((f) => {
      const s = createSpriteBuf(16, 24);
      s.vline(8, 0, 6, RAMPS.STEEL[2]);
      s.rect(4, 6, 8, 2, RAMPS.STEEL[3]);
      s.rect(5, 8, 6, 10, b.glow[2 + (f === 1 ? 1 : 0)]);
      s.rect(6, 9, 4, 8, b.glow[4]);
      if (f === 1) s.rect(7, 11, 2, 4, PURE_WHITE);
      s.vline(4, 8, 17, RAMPS.STEEL[2]);
      s.vline(11, 8, 17, RAMPS.STEEL[1]);
      s.rect(4, 18, 8, 2, RAMPS.STEEL[2]);
      s.rect(6, 20, 4, 2, RAMPS.STEEL[1]);
      s.outline(INK);
      return s;
    });
    writeStrip(manifest, {
      id: 'ENV_Frozen_FrostLantern', relPath: `${dir}/ENV_Frozen_FrostLantern.png`,
      category: 'Environment', biome: b.id, pivot: 'top_center',
      notes: 'Hanging luminous frost lantern (3f, 16x24)',
    }, lanFrames);

    // Icicle Cluster (16x24)
    const ici = createSpriteBuf(16, 24);
    const ac = b.accent;
    for (const [cx, len, w] of [[4, 14, 2.5], [8, 22, 3.0], [12, 16, 2.2]]) {
      for (let y = 0; y < len; y++) {
        const hw = Math.max(0.4, (1 - y / len) * w);
        for (let x = Math.round(cx - hw); x <= Math.round(cx + hw); x++) {
          ici.px(x, y, x < cx ? ac[4] : x === Math.round(cx) ? ac[3] : ac[2]);
        }
      }
    }
    ici.outline(INK);
    writeAsset(manifest, {
      id: 'ENV_Frozen_IcicleCluster', relPath: `${dir}/ENV_Frozen_IcicleCluster.png`,
      category: 'Environment', biome: b.id, pivot: 'top_center',
      notes: 'Ceiling glacial icicle cluster (16x24)',
    }, ici.toImage());

    // Frozen Arch (32x32) with carved ice-stone blocks & hanging soffit icicles
    const arch = createSpriteBuf(32, 32);
    for (let y = 0; y < 32; y++) {
      for (let x = 0; x < 32; x++) {
        const dx = (x - 15.5) / 10;
        const innerY = 18 - Math.sqrt(Math.max(0, 1 - dx * dx)) * 10;
        const inOpening = x >= 6 && x <= 25 && y >= innerY;
        if (inOpening) continue;
        if (y < 2 && (x < 3 || x > 28)) continue;
        const brick = (y >= 7 && (y % 6 === 0 || ((x + ((y / 6) | 0) * 4) % 8 === 0)));
        let col = y < 3 ? ac[4] : y < 6 ? ac[3] : brick ? b.stone[1] : x < 16 ? b.stone[3] : b.stone[2];
        if ((x === 5 || x === 26) && y >= 14) col = ac[3];
        if (Math.abs(y - innerY) < 1.3 && x >= 6 && x <= 25) col = ac[3];
        arch.px(x, y, col);
      }
    }
    // Delicate hanging icicles along arch inner roof
    for (const [ix, iy, len] of [[10, 10, 5], [16, 8, 7], [21, 10, 4]]) {
      for (let dy = 0; dy < len; dy++) arch.px(ix, iy + dy, dy < 2 ? ac[4] : ac[3]);
    }
    arch.outline(INK);
    writeAsset(manifest, {
      id: 'ENV_Frozen_FrozenArch', relPath: `${dir}/ENV_Frozen_FrozenArch.png`,
      category: 'Environment', biome: b.id, pivot: 'bottom_center',
      notes: 'Ice-encrusted subterranean archway (32x32)',
    }, arch.toImage());
  } else {
    // Ancient Ruins Wall Torch (16x24, 4f warm torchlight on gold bracket)
    writeStrip(manifest, {
      id: 'ENV_Ruins_WallTorch', relPath: `${dir}/ENV_Ruins_WallTorch.png`,
      category: 'Environment', biome: b.id, pivot: 'bottom_center',
      notes: 'Ornate gold temple wall torch with warm torchlight (4f, 16x24)',
    }, [0, 1, 2, 3].map((f) => buildTorch(f, b.accent, b.light)));

    // Glowing Turquoise Glyph Slab (16x24, 2f)
    const slabFrames = [0, 1].map((f) => {
      const s = createSpriteBuf(16, 24);
      s.rect(2, 2, 12, 21, b.stone[2]);
      s.hline(3, 12, 1, b.stone[4]);
      s.vline(2, 2, 22, b.stone[3]);
      s.vline(13, 2, 22, b.stone[0]);
      // Desaturated gold border inlays
      s.hline(4, 11, 3, b.accent[3]);
      s.hline(4, 11, 20, b.accent[2]);
      // Luminous turquoise ancient rune carving
      const gc = f ? b.glow[4] : b.glow[3];
      s.rect(6, 6, 4, 2, gc);
      s.vline(7, 8, 16, gc); s.vline(8, 8, 16, f ? PURE_WHITE : b.glow[4]);
      s.hline(5, 10, 11, gc);
      s.rect(5, 16, 6, 2, gc);
      s.outline(INK);
      return s;
    });
    writeStrip(manifest, {
      id: 'ENV_Ruins_GlyphSlab', relPath: `${dir}/ENV_Ruins_GlyphSlab.png`,
      category: 'Environment', biome: b.id, pivot: 'bottom_center',
      notes: 'Carved stone monolith with pulsing turquoise rune (2f, 16x24)',
    }, slabFrames);

    // Ornate Ruin Pillar (16x32)
    const rpil = createSpriteBuf(16, 32);
    rpil.rect(2, 0, 12, 4, b.accent[2]);
    rpil.hline(2, 13, 0, b.accent[4]);
    rpil.rect(4, 4, 8, 24, b.stone[2]);
    rpil.vline(5, 4, 27, b.stone[3]);
    rpil.vline(7, 4, 27, b.stone[1]);
    rpil.vline(10, 4, 27, b.stone[1]);
    rpil.rect(3, 14, 10, 2, b.accent[3]);
    rpil.rect(2, 28, 12, 4, b.accent[2]);
    rpil.hline(2, 13, 28, b.accent[3]);
    writeAsset(manifest, {
      id: 'ENV_Ruins_Pillar', relPath: `${dir}/ENV_Ruins_Pillar.png`,
      category: 'Environment', biome: b.id,
      notes: 'Fluted ancient temple stone pillar with desaturated gold trim (16x32)',
    }, rpil.toImage());

    // Seamless Vertical Hanging Chain (8x32) — 8px link period starting mid-bar so y=0 === y=31 seamlessly!
    const chain = createSpriteBuf(8, 32);
    for (let y = 0; y < 32; y++) {
      const m = y % 8;
      if (m === 0 || m === 1 || m === 6 || m === 7) {
        // Side-facing vertical iron link bar (spans across seam y=31 -> y=0)
        chain.px(2, y, INK);
        chain.px(3, y, m === 1 || m === 7 ? RAMPS.STEEL[3] : RAMPS.STEEL[2]);
        chain.px(4, y, RAMPS.STEEL[1]);
        chain.px(5, y, INK);
      } else if (m === 2 || m === 5) {
        // Oval link top/bottom horizontal collar
        chain.px(1, y, INK);
        chain.px(2, y, m === 2 ? RAMPS.STEEL[4] : RAMPS.STEEL[2]);
        chain.px(3, y, m === 2 ? RAMPS.STEEL[3] : RAMPS.STEEL[2]);
        chain.px(4, y, RAMPS.STEEL[2]);
        chain.px(5, y, RAMPS.STEEL[1]);
        chain.px(6, y, INK);
      } else {
        // Oval link open sides (m === 3 || m === 4)
        chain.px(1, y, INK);
        chain.px(2, y, RAMPS.STEEL[3]);
        chain.px(5, y, RAMPS.STEEL[1]);
        chain.px(6, y, INK);
      }
    }
    writeAsset(manifest, {
      id: 'ENV_Ruins_HangingChain', relPath: `${dir}/ENV_Ruins_HangingChain.png`,
      category: 'Environment', biome: b.id, tileable: 'vertical',
      notes: 'Seamless vertically tileable iron dungeon chain (8x32)',
    }, chain.toImage());
  }
}

export function generateEnvironments(manifest) {
  let seed = 101;
  for (const b of BIOME_LIST) {
    const dir = `Environments/${b.folder}`;

    writeAsset(manifest, {
      id: `ENV_${b.prefix}_Platform_Standard`,
      relPath: `${dir}/ENV_${b.prefix}_Platform_Standard.png`,
      category: 'Environment', biome: b.id,
      frameWidth: 16, frameHeight: 8, cols: 3, rows: 1, frameCount: 3,
      tileable: 'platform_3slice',
      notes: `${b.id} standard modular 3-slice stone platform (3x 16x8 tiles)`,
    }, buildStandardPlatform(b, seed));

    writeAsset(manifest, {
      id: `ENV_${b.prefix}_Platform_Themed`,
      relPath: `${dir}/ENV_${b.prefix}_Platform_Themed.png`,
      category: 'Environment', biome: b.id,
      frameWidth: 16, frameHeight: 8, cols: 3, rows: 1, frameCount: 3,
      tileable: 'platform_3slice',
      notes: `${b.id} biome-signature themed platform (moss / ember-stone / ice / gold-glyph, 3x 16x8)`,
    }, buildThemedPlatform(b, seed + 3));

    writeAsset(manifest, {
      id: `ENV_${b.prefix}_Platform_Floating`,
      relPath: `${dir}/ENV_${b.prefix}_Platform_Floating.png`,
      category: 'Environment', biome: b.id,
      notes: `${b.id} modular floating rock island platform (32x12)`,
    }, buildFloatingPlatform(b, seed + 7));

    writeAsset(manifest, {
      id: `ENV_${b.prefix}_Platform_Dangerous`,
      relPath: `${dir}/ENV_${b.prefix}_Platform_Dangerous.png`,
      category: 'Environment', biome: b.id,
      frameWidth: 16, frameHeight: 12, cols: 3, rows: 1, frameCount: 3,
      tileable: 'platform_3slice',
      notes: `${b.id} high-contrast dangerous hazard platform (3x 16x12 tiles)`,
    }, buildDangerousPlatform(b, seed + 13));

    writeAsset(manifest, {
      id: `ENV_${b.prefix}_Wall_Tileset`,
      relPath: `${dir}/ENV_${b.prefix}_Wall_Tileset.png`,
      category: 'Environment', biome: b.id,
      frameWidth: 16, frameHeight: 16, cols: 4, rows: 4, frameCount: 16,
      tileable: 'grid',
      notes: `${b.id} 4x4 Unity Tilemap wall & terrain tileset (16x16 tiles)`,
    }, buildWallTileset(b, seed + 19));

    writeAsset(manifest, {
      id: `ENV_${b.prefix}_BG_Far`,
      relPath: `${dir}/ENV_${b.prefix}_BG_Far.png`,
      category: 'Environment', biome: b.id,
      opaque: true, tileable: 'vertical',
      notes: `${b.id} seamless vertical far parallax background (180x320, compressed dark haze)`,
    }, buildParallaxFar(b, seed + 29));

    writeAsset(manifest, {
      id: `ENV_${b.prefix}_BG_Mid`,
      relPath: `${dir}/ENV_${b.prefix}_BG_Mid.png`,
      category: 'Environment', biome: b.id,
      tileable: 'vertical',
      notes: `${b.id} seamless vertical mid parallax cave walls & details (180x320, transparent)`,
    }, buildParallaxMid(b, seed + 37));

    writeAsset(manifest, {
      id: `ENV_${b.prefix}_FG_Overlay`,
      relPath: `${dir}/ENV_${b.prefix}_FG_Overlay.png`,
      category: 'Environment', biome: b.id,
      allowSoftAlpha: true, tileable: 'vertical',
      notes: `${b.id} seamless vertical foreground edge framing overlay (180x320, unobstructed center)`,
    }, buildParallaxFG(b, seed + 43));

    buildBiomeProps(manifest, b);
    seed += 53;
  }
}
