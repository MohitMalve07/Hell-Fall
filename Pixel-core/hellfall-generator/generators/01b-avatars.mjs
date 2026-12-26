// @ts-check
// Playable Character Avatar Collection (6 unlockable avatars x 8 animations @ 24x32 + 32x32 portrait = 54 PNGs).
// Each avatar features a genuinely distinct pixel-art silhouette, headgear, face/visor, outfit,
// flowing cape/scarf, backpack, boots, and weapon styling while matching Default Explorer's exact
// 24x32 frame dimensions, frame counts, proportions, 1px #0A0C18 dark outline, and 16 PPU density.

import { createSpriteBuf, writeStrip, writeAsset, INK, RAMPS } from '../lib/canvas.mjs';
import { PURE_WHITE, WARM_WHITE } from '../lib/palettes.mjs';

export const AVATAR_DEFS = [
  {
    key: 'ShadowDiver',
    idPrefix: 'CHR_ShadowDiver',
    portraitId: 'UI_Portrait_ShadowDiver',
    displayName: 'Shadow Diver',
    headStyle: 'hood_visor',
    suitStyle: 'stealth',
    scarfStyle: 'tattered',
    weaponStyle: 'plasma',
    p: {
      // Deep indigo-violet stealth hood
      H0: 0x16122B, H1: 0x262148, H2: 0x453D73, H3: 0x6B61A6, H4: 0x9C92D4,
      // Cyan optical visor glow
      L0: 0x38A8C9, L1: 0x62D8E8, L2: 0xCCF8FF,
      // Shadowed face mask
      S0: 0x0E0F1F, S1: 0x171A30, S2: 0x222642, S3: 0x33395C,
      // Tattered violet-cyan spectral cape/scarf
      R0: 0x2A184A, R1: 0x4D2A7D, R2: 0x7A44B8, R3: 0xA86AE0, R4: 0x62D8E8,
      // Sleek obsidian-indigo rig
      T0: 0x131629, T1: 0x222742, T2: 0x353D61, T3: 0x56608C,
      // Dark stealth boots
      B0: 0x0E101C, B1: 0x1D2136, B2: 0x323854, B3: 0x62D8E8,
      // Weapon & accents
      M0: 0x181B2B, M1: 0x2D334D, M2: 0x525C80, M3: 0x8996BD, M4: 0xCCF8FF,
      G0: 0x1E6B8A, G1: 0x38A8C9, G2: 0x62D8E8,
      C0: 0x1E6B8A, C1: 0x62D8E8, C2: 0xCCF8FF,
      A0: 0x2A184A, A1: 0x4D2A7D, A2: 0x7A44B8,
      F0: 0x38A8C9, F1: 0x62D8E8, F2: 0xCCF8FF, F3: PURE_WHITE,
      K: INK,
    },
  },
  {
    key: 'MagmaSurvivor',
    idPrefix: 'CHR_MagmaSurvivor',
    portraitId: 'UI_Portrait_MagmaSurvivor',
    displayName: 'Magma Survivor',
    headStyle: 'volcanic_helm',
    suitStyle: 'armored',
    scarfStyle: 'ember_cape',
    weaponStyle: 'thermal',
    p: {
      // Heavy bronze-charcoal volcanic helmet
      H0: 0x2E1A14, H1: 0x543124, H2: 0x85523D, H3: 0xC2825A, H4: 0xF2BE8A,
      // Glowing molten furnace visor
      L0: 0xE85D24, L1: 0xFFA229, L2: 0xFFF08A,
      // Dark interior faceplate
      S0: 0x1A1113, S1: 0x2E1B18, S2: 0x4A2B24, S3: 0x6E4236,
      // Blazing ember-orange mantle
      R0: 0x6E1B12, R1: 0xB83214, R2: 0xE85D24, R3: 0xFFA229, R4: 0xFFE45E,
      // Volcanic iron-bronze armor
      T0: 0x241514, T1: 0x422621, T2: 0x693E33, T3: 0x99604B,
      // Heavy heat-forged greaves
      B0: 0x171012, B1: 0x2E1E1D, B2: 0x4D322E, B3: 0xFFA229,
      // Thermal cannon
      M0: 0x21191D, M1: 0x3E3036, M2: 0x665257, M3: 0x9E8484, M4: 0xDEC8C1,
      G0: 0xB83214, G1: 0xFFA229, G2: 0xFFF08A,
      C0: 0xE85D24, C1: 0xFFA229, C2: 0xFFF08A,
      A0: 0x543124, A1: 0x85523D, A2: 0xC2825A,
      F0: 0xB83214, F1: 0xE85D24, F2: 0xFFE45E, F3: PURE_WHITE,
      K: INK,
    },
  },
  {
    key: 'BoneHunter',
    idPrefix: 'CHR_BoneHunter',
    portraitId: 'UI_Portrait_BoneHunter',
    displayName: 'Bone Hunter',
    headStyle: 'horned_skull',
    suitStyle: 'rib_cuirass',
    scarfStyle: 'tattered',
    weaponStyle: 'bone_gun',
    p: {
      // Pale ivory horned skull-helm
      H0: 0x595148, H1: 0x8F8578, H2: 0xC9BFA8, H3: 0xEBE2CC, H4: 0xFFFDF2,
      // Fierce glowing crimson predator eyes
      L0: 0xB81D38, L1: 0xFF465F, L2: 0xFFB0BC,
      // Dark skull shadow cavities
      S0: 0x140E18, S1: 0x241B29, S2: 0x382C3E, S3: 0x595148,
      // Blood-crimson trophy mantle
      R0: 0x4A0C1C, R1: 0x8F182E, R2: 0xC92B45, R3: 0xEF5967, R4: 0xFF99A2,
      // Dark gunmetal + bone rib armor
      T0: 0x161724, T1: 0x282A3D, T2: 0x41445E, T3: 0x676B8A,
      // Spiked hunter boots
      B0: 0x10101A, B1: 0x222233, B2: 0x3B3B52, B3: 0xEBE2CC,
      // Bone-plated scatter blaster
      M0: 0x221E24, M1: 0x474045, M2: 0x8F8578, M3: 0xC9BFA8, M4: 0xFFFDF2,
      G0: 0x8F182E, G1: 0xEF5967, G2: 0xFFB0BC,
      C0: 0xB81D38, C1: 0xFF465F, C2: 0xFFB0BC,
      A0: 0x8F8578, A1: 0xC9BFA8, A2: 0xFFFDF2,
      F0: 0xC92B45, F1: 0xFF465F, F2: 0xFFE45E, F3: PURE_WHITE,
      K: INK,
    },
  },
  {
    key: 'TreasureSeeker',
    idPrefix: 'CHR_TreasureSeeker',
    portraitId: 'UI_Portrait_TreasureSeeker',
    displayName: 'Treasure Seeker',
    headStyle: 'explorer_hat',
    suitStyle: 'trench_coat',
    scarfStyle: 'gold_sash',
    weaponStyle: 'relic_pistol',
    p: {
      // Wide-brimmed adventurer leather-gold hat
      H0: 0x472610, H1: 0x7A441A, H2: 0xB36B24, H3: 0xE69A28, H4: 0xFFD978,
      // Turquoise jewel hatband / goggles glint
      L0: 0x248291, L1: 0x62D8E8, L2: 0xCCF8FF,
      // Warm adventurer skin
      S0: 0x754234, S1: 0xB87358, S2: 0xE3A484, S3: 0xFCD2B6,
      // Gleaming gilded treasure sash
      R0: 0x6E3E12, R1: 0xA8641C, R2: 0xE69A28, R3: 0xFFC857, R4: 0xFFF2B2,
      // Rich emerald-teal adventurer coat
      T0: 0x11362C, T1: 0x1D5947, T2: 0x2F8568, T3: 0x52B892,
      // Polished chestnut explorer boots
      B0: 0x29150C, B1: 0x4D2A18, B2: 0x784426, B3: 0xFFC857,
      // Gilded relic pistol
      M0: 0x4D2C10, M1: 0x8F5619, M2: 0xD99226, M3: 0xFFC857, M4: 0xFFF2B2,
      G0: 0xA8641C, G1: 0xFFC857, G2: 0xFFF2B2,
      C0: 0x248291, C1: 0x62D8E8, C2: 0xCCF8FF,
      A0: 0x4A2918, A1: 0x754228, A2: 0xA6653F,
      F0: 0xE69A28, F1: 0xFFC857, F2: 0xFFF2B2, F3: PURE_WHITE,
      K: INK,
    },
  },
  {
    key: 'AbyssWalker',
    idPrefix: 'CHR_AbyssWalker',
    portraitId: 'UI_Portrait_AbyssWalker',
    displayName: 'Abyss Walker',
    headStyle: 'rune_crown',
    suitStyle: 'mystic_robe',
    scarfStyle: 'ethereal',
    weaponStyle: 'glyph_caster',
    p: {
      // Ornate ancient-ruins violet hood & circlet
      H0: 0x1F1536, H1: 0x3A2861, H2: 0x634899, H3: 0x9476CC, H4: 0xD4C2FF,
      // Luminous turquoise-cyan arcane runes
      L0: 0x2D7578, L1: 0x62D8E8, L2: 0xCCF8FF,
      // Enigmatic void face beneath hood
      S0: 0x0C091A, S1: 0x17112E, S2: 0x241B45, S3: 0x3A2861,
      // Ethereal glowing turquoise-lavender ribbons
      R0: 0x1A4247, R1: 0x2D7578, R2: 0x4BB8BD, R3: 0x82EDE8, R4: 0xD4FAFF,
      // Royal violet & temple gold robe
      T0: 0x1A122B, T1: 0x2F204D, T2: 0x4E3678, T3: 0x7757AB,
      // Rune-plated abyssal boots
      B0: 0x120E21, B1: 0x241C3D, B2: 0x3F3366, B3: 0x82EDE8,
      // Arcane glyph caster
      M0: 0x302445, M1: 0x5E4B78, M2: 0xA68B4B, M3: 0xDFC478, M4: 0xFFF3C4,
      G0: 0x786232, G1: 0xCFB572, G2: 0xFFF3C4,
      C0: 0x2D7578, C1: 0x62D8E8, C2: 0xD4FAFF,
      A0: 0x786232, A1: 0xCFB572, A2: 0xFFF3C4,
      F0: 0x2D7578, F1: 0x62D8E8, F2: 0xD4FAFF, F3: PURE_WHITE,
      K: INK,
    },
  },
  {
    key: 'HellConqueror',
    idPrefix: 'CHR_HellConqueror',
    portraitId: 'UI_Portrait_HellConqueror',
    displayName: 'Hell Conqueror',
    headStyle: 'demon_crown',
    suitStyle: 'sovereign_plate',
    scarfStyle: 'royal_cape',
    weaponStyle: 'infernal_cannon',
    p: {
      // Obsidian & molten-gold sovereign horned helm
      H0: 0x1A1121, H1: 0x36223D, H2: 0x5E3A5E, H3: 0xFFC857, H4: 0xFFF2B2,
      // Blazing ruby-gold sovereign eyes
      L0: 0xDE2B47, L1: 0xFF9B2E, L2: 0xFFF2B2,
      // Deep obsidian faceplate
      S0: 0x100A14, S1: 0x1F1426, S2: 0x33203B, S3: 0x4D3054,
      // Majestic crimson & gold war cape
      R0: 0x590E1F, R1: 0xA61932, R2: 0xE6304C, R3: 0xFF5C6C, R4: 0xFFC857,
      // Heavy infernal obsidian plate with gold filigree
      T0: 0x17101F, T1: 0x2B1D38, T2: 0x4A3157, T3: 0x784E7D,
      // Gilded sovereign sabatons
      B0: 0x120B17, B1: 0x2B1C33, B2: 0x523457, B3: 0xFFC857,
      // Infernal gilded relic cannon
      M0: 0x1E1426, M1: 0x452B4D, M2: 0xA8641C, M3: 0xFFC857, M4: 0xFFF2B2,
      G0: 0xA8641C, G1: 0xFFC857, G2: 0xFFF2B2,
      C0: 0xDE2B47, C1: 0xFF9B2E, C2: 0xFFF2B2,
      A0: 0xA8641C, A1: 0xFFC857, A2: 0xFFF2B2,
      F0: 0xDE2B47, F1: 0xFFA229, F2: 0xFFF2B2, F3: PURE_WHITE,
      K: INK,
    },
  },
];

/**
 * Draw custom headgear & face for each avatar (24x32 frame) so every avatar has an unmistakable silhouette.
 */
function drawAvatarHead(s, def, hx, hy, hurtEyes) {
  const P = def.p;
  const style = def.headStyle;

  if (style === 'hood_visor') {
    // Pointed stealth hood framing dark mask & glowing cyan twin optical slits
    s.rect(hx - 4, hy + 1, 9, 7, P.H1);
    s.rect(hx - 3, hy, 7, 2, P.H2);
    s.rect(hx - 2, hy - 1, 4, 1, P.H3); // pointed hood peak
    s.rect(hx - 4, hy + 1, 3, 5, P.H3); // top-left highlight ridge
    s.px(hx - 2, hy, P.H4);
    s.vline(hx + 4, hy + 1, hy + 7, P.H0);
    // Dark recessed mask face
    s.rect(hx - 2, hy + 3, 6, 5, P.S1);
    s.hline(hx - 2, hx + 3, hy + 7, P.S3); // respirator jaw guard
    if (hurtEyes) {
      s.px(hx - 1, hy + 4, P.F3); s.px(hx + 2, hy + 5, P.F3);
    } else {
      // Glowing sleek cyan twin visor slits
      s.rect(hx - 1, hy + 4, 2, 2, P.L1);
      s.px(hx - 1, hy + 4, P.L2);
      s.rect(hx + 2, hy + 4, 2, 2, P.L1);
      s.px(hx + 2, hy + 4, P.L2);
    }
  } else if (style === 'volcanic_helm') {
    // Broad riveted bronze blast helmet with glowing furnace slit visor
    s.rect(hx - 4, hy + 1, 9, 7, P.H2);
    s.rect(hx - 3, hy, 7, 2, P.H3);
    s.rect(hx - 2, hy, 3, 2, P.H4);
    s.vline(hx - 4, hy + 2, hy + 7, P.H3);
    s.vline(hx + 4, hy + 2, hy + 7, P.H1);
    s.hline(hx - 4, hx + 4, hy + 7, P.H0);
    // Top crest rivet plate
    s.rect(hx - 1, hy - 1, 3, 2, P.H3);
    s.px(hx, hy - 1, P.H4);
    // Wide glowing furnace visor with vertical heat grate bars
    s.rect(hx - 3, hy + 3, 7, 3, P.S0);
    if (hurtEyes) {
      s.hline(hx - 2, hx + 2, hy + 4, P.F3);
    } else {
      s.rect(hx - 2, hy + 4, 5, 2, P.L0);
      s.hline(hx - 2, hx + 2, hy + 4, P.L1);
      s.px(hx - 1, hy + 4, P.L2);
      s.px(hx + 1, hy + 4, P.L2);
      s.px(hx, hy + 5, P.S1); // central blast bar
    }
  } else if (style === 'horned_skull') {
    // Curved ivory horns on crown (signature silhouette!)
    s.px(hx - 5, hy - 1, P.H4);
    s.rect(hx - 5, hy, 2, 2, P.H3);
    s.px(hx - 4, hy + 1, P.H2);
    s.px(hx + 5, hy - 1, P.H3);
    s.rect(hx + 4, hy, 2, 2, P.H2);
    s.px(hx + 4, hy + 1, P.H1);
    // Ivory skull cranium
    s.rect(hx - 3, hy + 1, 7, 6, P.H2);
    s.rect(hx - 2, hy, 5, 2, P.H3);
    s.rect(hx - 2, hy + 1, 3, 3, P.H4);
    s.vline(hx + 3, hy + 1, hy + 6, P.H1);
    // Jaw teeth notches at bottom
    s.rect(hx - 2, hy + 7, 5, 1, P.H2);
    s.px(hx - 1, hy + 7, P.S0);
    s.px(hx + 1, hy + 7, P.S0);
    // Dark recessed eye sockets + glowing red hunter eyes
    s.rect(hx - 2, hy + 4, 2, 2, P.S0);
    s.rect(hx + 1, hy + 4, 2, 2, P.S0);
    if (!hurtEyes) {
      s.px(hx - 1, hy + 4, P.L1);
      s.px(hx + 2, hy + 4, P.L1);
      s.px(hx - 1, hy + 5, P.L0);
      s.px(hx + 2, hy + 5, P.L0);
    } else {
      s.px(hx - 1, hy + 4, P.F3);
      s.px(hx + 2, hy + 4, P.F3);
    }
  } else if (style === 'explorer_hat') {
    // Adventurer face + hair
    s.rect(hx - 3, hy + 4, 7, 4, P.S2);
    s.rect(hx - 3, hy + 4, 2, 4, P.S3);
    s.vline(hx + 3, hy + 4, hy + 7, P.S1);
    s.rect(hx - 4, hy + 4, 1, 3, P.A1);
    s.rect(hx + 3, hy + 4, 1, 2, P.A0);
    if (hurtEyes) {
      s.px(hx - 1, hy + 5, P.K); s.px(hx, hy + 6, P.K);
      s.px(hx + 2, hy + 5, P.K); s.px(hx + 1, hy + 6, P.K);
    } else {
      s.vline(hx - 1, hy + 5, hy + 6, P.K);
      s.vline(hx + 2, hy + 5, hy + 6, P.K);
      s.px(hx - 1, hy + 5, WARM_WHITE);
      s.px(hx + 2, hy + 5, WARM_WHITE);
    }
    // Wide-brimmed adventurer hat (overhangs left & right by 2px!)
    s.rect(hx - 3, hy, 7, 3, P.H2);
    s.rect(hx - 2, hy - 1, 5, 2, P.H3);
    s.rect(hx - 2, hy, 3, 2, P.H4);
    s.hline(hx - 6, hx + 6, hy + 3, P.H2); // iconic wide brim
    s.hline(hx - 6, hx + 1, hy + 3, P.H3);
    s.hline(hx + 3, hx + 6, hy + 3, P.H1);
    // Gold hatband + bright turquoise jewel centerpiece
    s.hline(hx - 3, hx + 3, hy + 2, P.G1);
    s.rect(hx, hy + 1, 2, 2, P.L1);
    s.px(hx, hy + 1, P.L2);
  } else if (style === 'rune_crown') {
    // Floating luminous arcane crystal hovering above hood peak!
    s.px(hx, hy - 2, P.L2);
    s.rect(hx - 1, hy - 1, 3, 1, P.L1);
    // Ornate violet temple hood + golden brow circlet
    s.rect(hx - 4, hy + 1, 9, 7, P.H1);
    s.rect(hx - 3, hy, 7, 2, P.H2);
    s.rect(hx - 4, hy + 1, 3, 6, P.H3);
    s.px(hx - 2, hy, P.H4);
    s.hline(hx - 3, hx + 3, hy + 2, P.G1); // gold temple circlet
    s.px(hx, hy + 2, P.L2);
    // Enigmatic deep void face with mystic glowing turquoise triad eyes
    s.rect(hx - 2, hy + 3, 5, 5, P.S0);
    if (hurtEyes) {
      s.hline(hx - 1, hx + 1, hy + 5, P.F3);
    } else {
      s.px(hx - 1, hy + 5, P.L1);
      s.px(hx + 1, hy + 5, P.L1);
      s.px(hx, hy + 4, P.L2); // third mystic brow eye
    }
  } else if (style === 'demon_crown') {
    // Tall swept obsidian-gold sovereign horns + central golden crown spire
    s.px(hx - 5, hy - 2, P.H4);
    s.px(hx - 5, hy - 1, P.H3);
    s.rect(hx - 4, hy, 2, 2, P.H2);
    s.px(hx + 5, hy - 2, P.H3);
    s.px(hx + 5, hy - 1, P.H3);
    s.rect(hx + 3, hy, 2, 2, P.H2);
    s.px(hx, hy - 2, P.H4); // central crown spike
    s.rect(hx - 1, hy - 1, 3, 2, P.H3);
    // Sovereign obsidian helm + gleaming golden brow trim
    s.rect(hx - 4, hy + 1, 9, 7, P.H1);
    s.rect(hx - 3, hy + 1, 4, 3, P.H2);
    s.hline(hx - 4, hx + 4, hy + 2, P.H3); // gold crown band
    s.px(hx, hy + 2, P.H4);
    s.hline(hx - 3, hx + 3, hy + 7, P.G1); // gilded chinplate
    // Shadow visor with blazing ruby-gold infernal eyes
    s.rect(hx - 3, hy + 3, 7, 4, P.S0);
    if (hurtEyes) {
      s.hline(hx - 2, hx + 2, hy + 4, P.F3);
    } else {
      s.rect(hx - 2, hy + 4, 2, 2, P.L0);
      s.px(hx - 1, hy + 4, P.L2);
      s.rect(hx + 1, hy + 4, 2, 2, P.L0);
      s.px(hx + 2, hy + 4, P.L2);
    }
  }
}

/**
 * Draw custom torso armor/robe details on a 24x32 frame.
 */
function drawAvatarTorso(s, def, sx, sy) {
  const P = def.p;
  // Base torso
  s.rect(sx - 3, sy + 1, 7, 5, P.T1);
  s.rect(sx - 3, sy + 1, 3, 5, P.T2);
  s.vline(sx + 3, sy + 1, sy + 5, P.T0);

  if (def.suitStyle === 'stealth') {
    // Diagonal stealth harness + glowing cyan chest node
    s.px(sx - 2, sy + 2, P.T3);
    s.px(sx, sy + 3, P.L1);
    s.px(sx + 1, sy + 4, P.T3);
    s.hline(sx - 3, sx + 3, sy + 5, P.B1);
    s.px(sx, sy + 5, P.L1);
  } else if (def.suitStyle === 'armored') {
    // Heavy volcanic bronze pauldrons + glowing magma furnace chest core
    s.rect(sx - 4, sy + 1, 2, 2, P.H3);
    s.rect(sx + 2, sy + 1, 2, 2, P.H2);
    s.rect(sx - 1, sy + 2, 3, 2, P.L0);
    s.px(sx, sy + 2, P.L2);
    s.hline(sx - 3, sx + 3, sy + 5, P.H1);
    s.rect(sx - 1, sy + 5, 2, 1, P.G1);
  } else if (def.suitStyle === 'rib_cuirass') {
    // Ivory rib-plates etched across dark chestplate
    s.hline(sx - 2, sx + 2, sy + 2, P.H3);
    s.hline(sx - 2, sx + 2, sy + 4, P.H2);
    s.vline(sx, sy + 2, sy + 4, P.H4);
    s.hline(sx - 3, sx + 3, sy + 5, P.B1);
    s.px(sx, sy + 5, P.L1);
  } else if (def.suitStyle === 'trench_coat') {
    // Emerald coat lapels + ornate golden belt & coin pouch
    s.vline(sx - 1, sy + 1, sy + 5, P.T3);
    s.vline(sx + 1, sy + 1, sy + 5, P.T0);
    s.hline(sx - 3, sx + 3, sy + 5, P.B1);
    s.rect(sx - 1, sy + 5, 3, 1, P.G1);
    s.px(sx, sy + 5, P.G2);
  } else if (def.suitStyle === 'mystic_robe') {
    // Vertical gold temple rune stole down center
    s.vline(sx, sy + 1, sy + 5, P.G1);
    s.px(sx, sy + 2, P.L1);
    s.px(sx, sy + 4, P.L2);
    s.hline(sx - 3, sx + 3, sy + 5, P.G0);
  } else if (def.suitStyle === 'sovereign_plate') {
    // Gilded horned pauldrons + blazing chest sigil
    s.rect(sx - 4, sy + 1, 2, 2, P.G1);
    s.px(sx - 4, sy + 1, P.G2);
    s.rect(sx + 2, sy + 1, 2, 2, P.G0);
    s.px(sx + 3, sy + 1, P.G1);
    s.rect(sx - 1, sy + 2, 3, 2, P.G1);
    s.px(sx, sy + 2, P.L0);
    s.hline(sx - 3, sx + 3, sy + 5, P.G1);
    s.px(sx, sy + 5, P.G2);
  }
}

/**
 * Modular builder for any unlockable Avatar (24x32) matching Default Explorer's animation kinematics.
 */
function buildAvatarFrame(def, opts = {}) {
  const P = def.p;
  const {
    cx = 12,
    headY = 6,
    bodyY = 16,
    leanX = 0,
    squashY = 0,
    scarfMode = 'idle',
    scarfPhase = 0,
    legMode = 'stand',
    legPhase = 0,
    gunMode = 'down',
    gunRecoil = 0,
    muzzle = false,
    stompGlow = false,
    dust = false,
    hurtEyes = false,
  } = opts;

  const s = createSpriteBuf(24, 32);
  const sy = bodyY + squashY;
  const sx = cx + leanX;

  // ---- 1. Flowing Cape / Scarf / Mantle (behind body) ----
  const isWideCape = def.scarfStyle === 'royal_cape' || def.scarfStyle === 'ember_cape';
  if (scarfMode === 'idle') {
    const sway = scarfPhase % 2;
    s.rect(sx - 6, sy + 1, 3, isWideCape ? 4 : 2, P.R2);
    s.rect(sx - 8, sy + 2 + sway, 3, isWideCape ? 4 : 2, P.R3);
    s.px(sx - 9, sy + 3 + sway, P.R1);
    s.px(sx - 7, sy + 1 + sway, P.R4);
  } else if (scarfMode === 'fall') {
    const w = [0, 1, -1][scarfPhase % 3];
    s.rect(sx - 5, sy - 2, 2, 3, P.R2);
    s.rect(sx - 7 + w, sy - 6, 3, 4, P.R3);
    s.rect(sx - 8 - w, sy - 10, 3, 4, P.R3);
    s.px(sx - 7 - w, sy - 11, P.R4);
    s.px(sx - 9 - w, sy - 9, P.R2);
    s.px(sx - 6 + w, sy - 5, P.R4);
    // Secondary ribbon / tattered cape fork
    s.rect(sx - 8, sy - 3 + w, 3, isWideCape ? 3 : 2, P.R2);
    s.rect(sx - 10 + w, sy - 5, 3, 2, P.R3);
    s.px(sx - 10 + w, sy - 5, P.R4);
    if (isWideCape) {
      s.vline(sx - 8 - w, sy - 10, sy - 7, P.R4); // gold/ember cape trim
    }
  } else if (scarfMode === 'trail') {
    const f = scarfPhase % 4;
    const wy = [0, -1, 0, 1][f];
    s.rect(sx - 6, sy, 3, isWideCape ? 3 : 2, P.R2);
    s.rect(sx - 9, sy - 1 + wy, 4, isWideCape ? 3 : 2, P.R3);
    s.rect(sx - 11, sy + wy, 3, 2, P.R2);
    s.px(sx - 8, sy - 1 + wy, P.R4);
    s.px(sx - 10, sy - 1 + wy, P.R3);
  } else if (scarfMode === 'stomp') {
    const f = scarfPhase % 2;
    s.rect(sx - 5, sy - 3, 2, 4, P.R2);
    s.rect(sx - 6 + f, sy - 8, 2, 5, P.R3);
    s.rect(sx - 7 + f, sy - 11, 2, 3, P.R4);
    s.rect(sx - 8 - f, sy - 6, 2, 3, P.R2);
    s.px(sx - 8 - f, sy - 7, P.R3);
  } else if (scarfMode === 'land') {
    const f = scarfPhase % 2;
    s.rect(sx - 7, sy + 1 - f, 4, isWideCape ? 3 : 2, P.R3);
    s.rect(sx - 9, sy + 2 - f, 3, 2, P.R2);
    s.px(sx - 7, sy + 1 - f, P.R4);
  }

  // ---- 2. Avatar-Themed Pack / Relic ----
  s.rect(sx - 5, sy + 1, 2, 5, P.T0);
  s.px(sx - 5, sy + 1, P.G1);
  s.px(sx - 5, sy + 4, P.L1);

  // ---- 3. Legs & Boots ----
  const ly = sy + 6;
  if (legMode === 'stand') {
    s.rect(sx - 3, ly, 3, 3, P.T0);
    s.rect(sx - 4, ly + 2, 4, 3, P.B1);
    s.hline(sx - 4, sx - 1, ly + 4, P.B0);
    s.px(sx - 3, ly + 2, P.B3);
    s.rect(sx + 1, ly, 3, 3, P.T1);
    s.rect(sx + 1, ly + 2, 4, 3, P.B2);
    s.hline(sx + 1, sx + 4, ly + 4, P.B0);
    s.px(sx + 2, ly + 2, P.B3);
  } else if (legMode === 'fall') {
    const p = legPhase % 3;
    const lOff = [0, -1, 1][p];
    const rOff = [1, 0, -1][p];
    s.rect(sx - 4, ly - 1 + lOff, 3, 3, P.T0);
    s.rect(sx - 5, ly + 1 + lOff, 4, 3, P.B1);
    s.px(sx - 4, ly + 1 + lOff, P.B3);
    s.rect(sx + 1, ly - 1 + rOff, 3, 3, P.T1);
    s.rect(sx + 1, ly + 1 + rOff, 4, 3, P.B2);
    s.px(sx + 2, ly + 1 + rOff, P.B3);
  } else if (legMode === 'walk') {
    const f = legPhase % 4;
    const poses = [
      { lx: -4, ly: 0, rx: 2, ry: -1 },
      { lx: -2, ly: 0, rx: 0, ry: 0 },
      { lx: 1, ly: -1, rx: -4, ry: 0 },
      { lx: -1, ly: 0, rx: -2, ry: 0 },
    ][f];
    s.rect(sx + poses.lx, ly + poses.ly, 3, 3, P.T0);
    s.rect(sx + poses.lx, ly + 2 + poses.ly, 4, 3, P.B1);
    s.px(sx + poses.lx + 1, ly + 2 + poses.ly, P.B3);
    s.rect(sx + poses.rx, ly + poses.ry, 3, 3, P.T1);
    s.rect(sx + poses.rx, ly + 2 + poses.ry, 4, 3, P.B2);
    s.px(sx + poses.rx + 1, ly + 2 + poses.ry, P.B3);
  } else if (legMode === 'stomp') {
    s.rect(sx - 3, ly - 1, 6, 3, P.T1);
    s.rect(sx - 4, ly + 2, 8, 4, P.B2);
    s.hline(sx - 4, sx + 3, ly + 5, P.B0);
    s.hline(sx - 3, sx + 2, ly + 2, P.B3);
    s.px(sx - 2, ly + 4, P.C1);
    s.px(sx + 1, ly + 4, P.C1);
  } else if (legMode === 'land') {
    const wide = legPhase === 0 ? 1 : 0;
    s.rect(sx - 4 - wide, ly - 1, 3, 2, P.T0);
    s.rect(sx - 5 - wide, ly + 1, 4, 3, P.B1);
    s.rect(sx + 1 + wide, ly - 1, 3, 2, P.T1);
    s.rect(sx + 1 + wide, ly + 1, 4, 3, P.B2);
    s.px(sx - 4 - wide, ly + 1, P.B3);
    s.px(sx + 2 + wide, ly + 1, P.B3);
  } else if (legMode === 'hurt') {
    s.rect(sx - 4, ly - 1, 3, 3, P.T0);
    s.rect(sx - 5, ly + 1, 4, 3, P.B1);
    s.rect(sx + 2, ly, 3, 3, P.T1);
    s.rect(sx + 2, ly + 2, 4, 3, P.B2);
  }

  // ---- 4. Custom Torso ----
  drawAvatarTorso(s, def, sx, sy);

  // ---- 5. Mantle / Collar ----
  s.rect(sx - 4, sy - 1, 9, 3, P.R3);
  s.hline(sx - 3, sx + 2, sy - 1, P.R4);
  s.hline(sx - 4, sx + 4, sy + 1, P.R1);
  s.rect(sx - 1, sy + 1, 3, 2, P.R3);
  s.px(sx, sy + 1, P.R4);

  // ---- 6. Custom Head, Mask, Helm, Horns, Hat or Crown ----
  const hx = cx + leanX;
  const hy = headY + squashY;
  drawAvatarHead(s, def, hx, hy, hurtEyes);

  // ---- 7. Avatar-Styled Downward Weapon ----
  if (gunMode === 'down' || gunMode === 'shoot') {
    const gx = sx + 4;
    const gy = sy + 2 - gunRecoil;
    s.rect(sx + 2, sy + 1, 2, 3, P.T2);
    s.px(sx + 3, sy + 3, P.G1);
    s.rect(gx, gy, 3, 6, P.M2);
    s.vline(gx, gy, gy + 5, P.M3);
    s.vline(gx + 2, gy + 1, gy + 5, P.M1);
    s.hline(gx, gx + 2, gy, P.M4);
    s.px(gx + 1, gy + 2, P.C1);
    s.px(gx + 1, gy + 3, P.C2);
    s.rect(gx, gy + 6, 3, 2, P.G1);
    s.px(gx + 1, gy + 6, P.G2);
    if (muzzle) {
      s.rect(gx, gy + 8, 3, 2, P.F2);
      s.px(gx + 1, gy + 8, P.F3);
      s.px(gx + 1, gy + 10, P.F1);
      s.px(gx - 1, gy + 8, P.F1);
      s.px(gx + 3, gy + 8, P.F1);
    }
  } else if (gunMode === 'side') {
    const gx = sx + 3;
    const gy = sy + 2;
    s.rect(sx + 1, sy + 2, 2, 2, P.T2);
    s.rect(gx, gy + 1, 4, 4, P.M2);
    s.hline(gx, gx + 3, gy + 1, P.M4);
    s.px(gx + 1, gy + 2, P.C1);
    s.rect(gx + 1, gy + 5, 2, 2, P.G1);
  } else if (gunMode === 'stomp') {
    s.rect(sx + 3, sy + 1, 2, 5, P.M2);
    s.px(sx + 3, sy + 1, P.M4);
    s.px(sx + 4, sy + 3, P.C1);
  } else if (gunMode === 'hurt') {
    s.rect(sx + 4, sy, 3, 5, P.M2);
    s.px(sx + 5, sy + 1, P.C1);
  }

  // ---- 8. Crisp 1px Dark Outline ----
  s.outline(INK, { sides: 'all', corners: false });

  // ---- 9. Optional Action Energy Effects ----
  if (stompGlow) {
    const g = scarfPhase % 2;
    s.hline(sx - 5, sx + 4, ly + 6, P.C2);
    s.hline(sx - 4, sx + 3, ly + 7, P.C1);
    s.px(sx - 6, ly + 4 - g, P.C1);
    s.px(sx + 5, ly + 4 - g, P.C1);
    s.vline(sx - 5, ly - 3 - g, ly + 1, P.C0);
    s.vline(sx + 5, ly - 3 - g, ly + 1, P.C0);
  }
  if (dust) {
    s.rect(sx - 8, ly + 3, 2, 2, P.H2);
    s.px(sx - 9, ly + 4, P.H1);
    s.rect(sx + 6, ly + 3, 2, 2, P.H2);
    s.px(sx + 8, ly + 4, P.H1);
  }

  return s;
}

/**
 * Custom 32x32 UI bust portrait matching UI_Portrait_Player.png scale, lighting, and 1px dark outline.
 */
function buildAvatarPortrait(def) {
  const P = def.p;
  const port = createSpriteBuf(32, 32);

  // Shoulders & outfit
  port.rect(7, 23, 18, 8, P.T1);
  port.rect(7, 23, 7, 8, P.T2);
  port.rect(20, 23, 5, 8, P.T0);
  if (def.suitStyle === 'armored' || def.suitStyle === 'sovereign_plate') {
    port.rect(5, 22, 4, 4, P.G1);
    port.rect(23, 22, 4, 4, P.G0);
    port.px(6, 22, P.G2);
    port.px(24, 22, P.G1);
  } else if (def.suitStyle === 'rib_cuirass') {
    port.hline(11, 20, 26, P.H3);
    port.hline(12, 19, 29, P.H2);
  } else if (def.suitStyle === 'mystic_robe') {
    port.rect(14, 24, 4, 7, P.G1);
    port.rect(15, 26, 2, 2, P.L1);
  }

  // Flowing collar / mantle / sash
  port.rect(6, 19, 20, 5, P.R3);
  port.hline(8, 23, 19, P.R4);
  port.hline(6, 25, 23, P.R1);
  port.rect(13, 23, 6, 5, P.R3);
  port.rect(14, 23, 2, 4, P.R4);
  port.rect(3, 21, 4, 5, P.R2);
  port.px(4, 21, P.R3);

  // Head & distinct silhouette per avatar
  const style = def.headStyle;
  if (style === 'hood_visor') {
    port.rect(7, 6, 18, 14, P.H1);
    port.rect(9, 4, 14, 4, P.H2);
    port.rect(12, 2, 8, 3, P.H3);
    port.rect(8, 6, 5, 11, P.H3);
    port.rect(12, 3, 4, 2, P.H4);
    port.rect(10, 10, 12, 10, P.S1);
    port.rect(10, 17, 12, 3, P.S3);
    // Glowing cyan twin optical slits
    port.rect(11, 12, 4, 3, P.L1);
    port.rect(11, 12, 2, 2, P.L2);
    port.rect(17, 12, 4, 3, P.L1);
    port.rect(17, 12, 2, 2, P.L2);
  } else if (style === 'volcanic_helm') {
    // Heavy riveted bronze blast helm + side breather vents + glowing furnace visor
    port.rect(7, 6, 18, 14, P.H2);
    port.rect(9, 4, 14, 4, P.H3);
    port.rect(13, 2, 6, 3, P.H3);
    port.rect(14, 2, 3, 2, P.H4);
    port.rect(8, 6, 6, 12, P.H3);
    port.rect(21, 6, 4, 13, P.H1);
    // Side industrial pressure vents / ear canisters (unmistakable industrial silhouette!)
    port.rect(5, 11, 2, 5, P.M2);
    port.px(5, 11, P.M4);
    port.rect(25, 11, 2, 5, P.M1);
    port.px(26, 11, P.M3);
    // Riveted brow visor hood
    port.hline(7, 24, 9, P.H4);
    port.hline(7, 24, 10, P.H0);
    port.hline(7, 24, 19, P.H0);
    // Glowing furnace visor grate
    port.rect(9, 11, 14, 5, P.S0);
    port.rect(10, 12, 12, 3, P.L0);
    port.hline(10, 21, 12, P.L1);
    port.rect(12, 12, 2, 2, P.L2);
    port.rect(18, 12, 2, 2, P.L2);
    port.vline(15, 11, 15, P.H1);
    port.vline(16, 11, 15, P.H0);
  } else if (style === 'horned_skull') {
    // Curved ivory horns
    port.rect(4, 3, 3, 3, P.H4);
    port.rect(5, 5, 4, 4, P.H3);
    port.rect(25, 3, 3, 3, P.H3);
    port.rect(23, 5, 4, 4, P.H2);
    // Ivory skull cranium
    port.rect(8, 6, 16, 12, P.H2);
    port.rect(10, 4, 12, 4, P.H3);
    port.rect(10, 5, 6, 6, P.H4);
    port.rect(21, 6, 3, 11, P.H1);
    // Teeth / jaw
    port.rect(11, 17, 10, 3, P.H2);
    port.vline(13, 18, 19, P.S0);
    port.vline(16, 18, 19, P.S0);
    port.vline(19, 18, 19, P.S0);
    // Dark eye sockets + glowing red hunter eyes
    port.rect(10, 11, 4, 4, P.S0);
    port.rect(18, 11, 4, 4, P.S0);
    port.rect(11, 12, 2, 2, P.L1);
    port.px(11, 12, P.L2);
    port.rect(19, 12, 2, 2, P.L1);
    port.px(19, 12, P.L2);
  } else if (style === 'explorer_hat') {
    // Face & determined eyes
    port.rect(9, 11, 14, 9, P.S2);
    port.rect(9, 11, 4, 9, P.S3);
    port.rect(20, 11, 3, 9, P.S1);
    port.rect(8, 11, 2, 5, P.A1);
    port.rect(22, 11, 2, 5, P.A0);
    port.rect(12, 13, 2, 3, P.K);
    port.px(12, 13, WARM_WHITE);
    port.rect(18, 13, 2, 3, P.K);
    port.px(18, 13, WARM_WHITE);
    // Wide-brimmed adventurer hat + gold band & turquoise jewel
    port.rect(9, 4, 14, 6, P.H2);
    port.rect(11, 3, 10, 3, P.H3);
    port.rect(11, 4, 5, 4, P.H4);
    port.rect(3, 9, 26, 3, P.H2);
    port.rect(3, 9, 14, 2, P.H3);
    port.hline(3, 28, 11, P.H1);
    port.rect(9, 7, 14, 2, P.G1);
    port.rect(14, 6, 4, 3, P.L1);
    port.rect(15, 7, 2, 1, P.L2);
  } else if (style === 'rune_crown') {
    // Floating void crystal shard (kept at y >= 1 so 1px dark outline fits cleanly at y = 0)
    port.rect(14, 2, 4, 2, P.L1);
    port.rect(15, 1, 2, 2, P.L2);
    // Ornate temple hood + gold circlet
    port.rect(7, 6, 18, 14, P.H1);
    port.rect(9, 5, 14, 4, P.H2);
    port.rect(8, 6, 5, 12, P.H3);
    port.rect(11, 5, 5, 3, P.H4);
    port.rect(9, 9, 14, 2, P.G1);
    port.rect(15, 9, 2, 2, P.L2);
    // Deep void face + glowing turquoise triad eyes
    port.rect(10, 11, 12, 9, P.S0);
    port.rect(11, 14, 3, 2, P.L1);
    port.px(12, 14, P.L2);
    port.rect(18, 14, 3, 2, P.L1);
    port.px(19, 14, P.L2);
    port.rect(15, 12, 2, 2, P.L2);
  } else if (style === 'demon_crown') {
    // Tall swept sovereign horns + central golden crown spire
    port.rect(4, 2, 3, 4, P.H3);
    port.px(4, 2, P.H4);
    port.rect(6, 5, 3, 4, P.H2);
    port.rect(25, 2, 3, 4, P.H3);
    port.rect(23, 5, 3, 4, P.H2);
    port.rect(14, 1, 4, 4, P.H3);
    port.rect(15, 1, 2, 3, P.H4);
    // Obsidian helm + golden brow & jaw trim
    port.rect(7, 6, 18, 14, P.H1);
    port.rect(9, 5, 14, 3, P.H2);
    port.rect(7, 8, 18, 2, P.H3);
    port.rect(11, 8, 6, 2, P.H4);
    port.rect(10, 18, 12, 2, P.G1);
    // Shadow visor + blazing ruby-gold eyes
    port.rect(9, 10, 14, 8, P.S0);
    port.rect(10, 12, 4, 3, P.L0);
    port.rect(11, 12, 2, 2, P.L1);
    port.px(11, 12, P.L2);
    port.rect(18, 12, 4, 3, P.L0);
    port.rect(19, 12, 2, 2, P.L1);
    port.px(19, 12, P.L2);
  }

  port.outline(INK);
  return port.toImage();
}

function generateSingleAvatar(manifest, def) {
  const P = def.p;
  const dir = `Characters/Avatars/${def.key}`;
  const id = def.idPrefix;

  // 1. Idle (2f, 48x32)
  writeStrip(manifest, {
    id: `${id}_Idle`,
    relPath: `${dir}/${id}_Idle.png`,
    category: 'Character',
    pivot: 'bottom_center',
    notes: `${def.displayName} idle breathing cycle (2f, 24x32 per frame)`,
  }, [
    buildAvatarFrame(def, { headY: 6, bodyY: 16, scarfMode: 'idle', scarfPhase: 0, legMode: 'stand', gunMode: 'down' }),
    buildAvatarFrame(def, { headY: 7, bodyY: 17, scarfMode: 'idle', scarfPhase: 1, legMode: 'stand', gunMode: 'down' }),
  ]);

  // 2. Fall (3f, 72x32)
  writeStrip(manifest, {
    id: `${id}_Fall`,
    relPath: `${dir}/${id}_Fall.png`,
    category: 'Character',
    pivot: 'center',
    notes: `${def.displayName} continuous downward fall (3f, 24x32 per frame)`,
  }, [
    buildAvatarFrame(def, { headY: 10, bodyY: 20, scarfMode: 'fall', scarfPhase: 0, legMode: 'fall', legPhase: 0, gunMode: 'down' }),
    buildAvatarFrame(def, { headY: 10, bodyY: 20, scarfMode: 'fall', scarfPhase: 1, legMode: 'fall', legPhase: 1, gunMode: 'down' }),
    buildAvatarFrame(def, { headY: 10, bodyY: 20, scarfMode: 'fall', scarfPhase: 2, legMode: 'fall', legPhase: 2, gunMode: 'down' }),
  ]);

  // 3. Move (4f, 96x32)
  writeStrip(manifest, {
    id: `${id}_Move`,
    relPath: `${dir}/${id}_Move.png`,
    category: 'Character',
    pivot: 'bottom_center',
    notes: `${def.displayName} horizontal movement cycle (4f, 24x32 per frame)`,
  }, [
    buildAvatarFrame(def, { headY: 6, bodyY: 16, leanX: 1, scarfMode: 'trail', scarfPhase: 0, legMode: 'walk', legPhase: 0, gunMode: 'side' }),
    buildAvatarFrame(def, { headY: 7, bodyY: 17, leanX: 1, scarfMode: 'trail', scarfPhase: 1, legMode: 'walk', legPhase: 1, gunMode: 'side' }),
    buildAvatarFrame(def, { headY: 6, bodyY: 16, leanX: 1, scarfMode: 'trail', scarfPhase: 2, legMode: 'walk', legPhase: 2, gunMode: 'side' }),
    buildAvatarFrame(def, { headY: 7, bodyY: 17, leanX: 1, scarfMode: 'trail', scarfPhase: 3, legMode: 'walk', legPhase: 3, gunMode: 'side' }),
  ]);

  // 4. Shoot (2f, 48x32)
  writeStrip(manifest, {
    id: `${id}_Shoot`,
    relPath: `${dir}/${id}_Shoot.png`,
    category: 'Character',
    pivot: 'center',
    notes: `${def.displayName} downward firing recoil (2f, 24x32 per frame)`,
  }, [
    buildAvatarFrame(def, { headY: 9, bodyY: 19, scarfMode: 'fall', scarfPhase: 0, legMode: 'fall', legPhase: 0, gunMode: 'shoot', gunRecoil: 1, muzzle: true }),
    buildAvatarFrame(def, { headY: 10, bodyY: 20, scarfMode: 'fall', scarfPhase: 1, legMode: 'fall', legPhase: 1, gunMode: 'down', gunRecoil: 0, muzzle: false }),
  ]);

  // 5. Stomp (2f, 48x32)
  writeStrip(manifest, {
    id: `${id}_Stomp`,
    relPath: `${dir}/${id}_Stomp.png`,
    category: 'Character',
    pivot: 'center',
    notes: `${def.displayName} boots-first stomp dive (2f, 24x32 per frame)`,
  }, [
    buildAvatarFrame(def, { headY: 11, bodyY: 20, scarfMode: 'stomp', scarfPhase: 0, legMode: 'stomp', gunMode: 'stomp', stompGlow: true }),
    buildAvatarFrame(def, { headY: 11, bodyY: 20, scarfMode: 'stomp', scarfPhase: 1, legMode: 'stomp', gunMode: 'stomp', stompGlow: true }),
  ]);

  // 6. Damage (2f, 48x32)
  const dmg0 = buildAvatarFrame(def, { headY: 7, bodyY: 17, leanX: -1, scarfMode: 'fall', scarfPhase: 1, legMode: 'hurt', gunMode: 'hurt', hurtEyes: true });
  dmg0.flash(PURE_WHITE, RAMPS.HAZARD_RED[3]);
  const dmg1 = buildAvatarFrame(def, { headY: 7, bodyY: 17, leanX: -1, scarfMode: 'fall', scarfPhase: 2, legMode: 'hurt', gunMode: 'hurt', hurtEyes: true });
  writeStrip(manifest, {
    id: `${id}_Damage`,
    relPath: `${dir}/${id}_Damage.png`,
    category: 'Character',
    pivot: 'center',
    notes: `${def.displayName} hit flash & stagger (2f, 24x32 per frame)`,
  }, [dmg0, dmg1]);

  // 7. Death (4f, 96x32)
  const d0 = buildAvatarFrame(def, { headY: 8, bodyY: 18, leanX: -2, scarfMode: 'fall', scarfPhase: 0, legMode: 'hurt', gunMode: 'hurt', hurtEyes: true });
  d0.flash(RAMPS.HAZARD_RED[4], RAMPS.HAZARD_RED[2]);

  const d1 = createSpriteBuf(24, 32);
  d1.disc(12, 16, 6, P.F1);
  d1.disc(12, 16, 4, P.F2);
  d1.disc(12, 16, 2, P.F3);
  d1.rect(7, 6, 7, 3, P.H3);
  d1.px(9, 7, P.L1);
  d1.rect(4, 15, 4, 2, P.R3);
  d1.rect(16, 18, 3, 2, P.R3);
  d1.rect(8, 23, 3, 3, P.B2);
  d1.rect(14, 22, 3, 3, P.B1);
  d1.outline(INK);

  const d2 = createSpriteBuf(24, 32);
  d2.rect(5, 4, 5, 3, P.H2);
  d2.px(6, 5, P.L1);
  d2.rect(15, 7, 2, 2, P.F2);
  d2.rect(4, 18, 2, 2, P.F1);
  d2.rect(18, 16, 2, 2, P.C1);
  d2.rect(10, 12, 4, 2, P.R3);
  d2.rect(13, 13, 3, 2, P.R2);
  d2.px(11, 12, P.R4);
  d2.rect(7, 25, 2, 2, P.F0);
  d2.rect(16, 24, 2, 2, P.F1);
  d2.outline(INK);

  const d3 = createSpriteBuf(24, 32);
  d3.rect(9, 14, 4, 2, P.R3);
  d3.rect(12, 15, 3, 1, P.R2);
  d3.px(10, 14, P.R4);
  d3.px(6, 9, P.F1);
  d3.px(18, 11, P.C1);
  d3.px(8, 22, P.R1);
  d3.px(16, 20, P.F0);
  d3.outline(INK);

  writeStrip(manifest, {
    id: `${id}_Death`,
    relPath: `${dir}/${id}_Death.png`,
    category: 'Character',
    pivot: 'center',
    notes: `${def.displayName} defeat dissolution (4f, 24x32 per frame)`,
  }, [d0, d1, d2, d3]);

  // 8. Landing (2f, 48x32)
  writeStrip(manifest, {
    id: `${id}_Landing`,
    relPath: `${dir}/${id}_Landing.png`,
    category: 'Character',
    pivot: 'bottom_center',
    notes: `${def.displayName} landing squash & dust (2f, 24x32 per frame)`,
  }, [
    buildAvatarFrame(def, { headY: 9, bodyY: 18, squashY: 1, scarfMode: 'land', scarfPhase: 0, legMode: 'land', legPhase: 0, gunMode: 'down', dust: true }),
    buildAvatarFrame(def, { headY: 7, bodyY: 17, squashY: 0, scarfMode: 'land', scarfPhase: 1, legMode: 'land', legPhase: 1, gunMode: 'down', dust: false }),
  ]);

  // 9. 32x32 UI Portrait
  writeAsset(manifest, {
    id: def.portraitId,
    relPath: `UI/${def.portraitId}.png`,
    category: 'UI',
    notes: `${def.displayName} close-up bust portrait for Avatar Collection & Unlock Toast (32x32)`,
  }, buildAvatarPortrait(def));
}

export function generateAvatars(manifest) {
  for (const def of AVATAR_DEFS) {
    generateSingleAvatar(manifest, def);
  }
}
