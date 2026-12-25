// @ts-check
// Authoritative HELL FALL palettes anchored directly to Art Bible v1.0 (§3, §4, §5, §7, §8, §10)
// Uses Pixel-Core's rampFrom / buildPalette / createStepper / compressTones for perceptual Oklab ramps.

import { rampFrom, buildPalette } from '../../.agents/skills/pixelcore/assets/engine/gfx/palette.js';
import { createStepper, compressTones } from '../../.agents/skills/pixelcore/assets/engine/paint/tone.js';

/** Exact 10 anchor hex colors from Art Bible v1.0 Section 3 */
export const ART_BIBLE_HEX = Object.freeze({
  DEEP_BG:      0x101326, // Deep navy
  DARK_BLUE:    0x192342, // Shadow / depth
  STONE:        0x45445F, // Cave structures
  MUTED_PURPLE: 0x665078, // Atmosphere
  MOSS_GREEN:   0x73965A, // Vegetation
  CYAN_GLOW:    0x62D8E8, // Glow / effects
  SCARF_RED:    0xEF5967, // Character scarf / accents
  GOLD_REWARD:  0xFFC857, // Coins / rewards
  HAZARD_RED:   0xFF465F, // Danger indicators
  UI_LIGHT:     0xF0E9FF, // Text / HUD
});

/** Universal crisp dark ink outline for foreground gameplay entities (never blends into stone/mid BG) */
export const INK = 0x0A0C18;
export const PURE_WHITE = 0xFFFFFF;
export const WARM_WHITE = 0xFFF8E8;
export const COOL_WHITE = 0xEEFAFF;

// ---- Shared Semantic Ramps (dark -> light, whole ramp steps) -----------------------------------

export const RAMPS = Object.freeze({
  // Universal metals, hazards, combat, pickups, UI
  STEEL:       [0x1C1E2E, 0x353952, 0x5E6582, 0x9AA3BD, 0xDCE3F2],
  DARK_METAL:  [0x121420, 0x25283B, 0x3F445E, 0x676E8C, 0x9BA3BF],
  GOLD:        [0x5C3414, 0xA8641C, 0xE69A28, 0xFFC857, 0xFFF2B2],
  CYAN:        [0x12384D, 0x1E6B8A, 0x38A8C9, 0x62D8E8, 0xCCF8FF],
  HAZARD_RED:  [0x4A0C1C, 0x9E1932, 0xDE2B47, 0xFF465F, 0xFFB0BC],
  SCARF_RED:   [0x591525, 0x9E263B, 0xCE3B4E, 0xEF5967, 0xFF99A2],
  ACID_GREEN:  [0x16421E, 0x2B822D, 0x52C43B, 0x8AF24B, 0xD8FF9E],
  FIRE_ORANGE: [0x59160E, 0xB33317, 0xE85D24, 0xFF9B2E, 0xFFE878],
  BLASTER_YEL: [0x7A480E, 0xCC8A18, 0xFFC838, 0xFFF08A, 0xFFFFE0],
  UI_LAVENDER: [0x231E38, 0x453C63, 0x7A6F9E, 0xBDB3DB, 0xF0E9FF],

  // Player character ramps (light hair/helmet, explorer suit, red scarf, dark boots, skin)
  PLAYER_HELM: [0x4D546B, 0x848FA8, 0xC4CDE0, 0xE8EEFA, 0xFFFFFF],
  PLAYER_HAIR: [0x6E5130, 0xB08852, 0xE3BE7E, 0xFADFAA],
  PLAYER_SKIN: [0x754234, 0xB87358, 0xE3A484, 0xFCD2B6],
  PLAYER_SUIT: [0x1C2640, 0x30426B, 0x4C6494, 0x7490C2],
  PLAYER_BOOT: [0x12131F, 0x232538, 0x3B3E57, 0x5C6080],

  // Enemy-specific ramps (Art Bible §5 + GDD §6)
  SLIME_PURP:  [0x2A1442, 0x56287D, 0x8842BA, 0xB86CE6, 0xE5B5FF],
  BAT_PURP:    [0x1A0F2B, 0x341E52, 0x56347D, 0x8055AD, 0xB28AD9],
  BUG_CARAPACE:[0x21192E, 0x3D3252, 0x62567A, 0x9487A8, 0xD1C5B4],
  BUG_GOLD:    [0x4A3818, 0x7D6128, 0xA68B4B, 0xD4BC7B, 0xF5E7B8],
  HUNTER_VOID: [0x140A1E, 0x2E143B, 0x571E4F, 0x94244E, 0xD63858],
});

// ---- Four Authoritative Biome Palettes (Art Bible §3) ------------------------------------------

export const BIOMES = Object.freeze({
  ForgottenCaverns: {
    id: 'ForgottenCaverns',
    prefix: 'Cavern',
    folder: 'ForgottenCaverns',
    bgDeep:   0x101326,
    bgShadow: 0x192342,
    haze:     0x1E2646,
    stone:    [0x192342, 0x2C314F, 0x45445F, 0x636182, 0x8885A8],
    atmo:     [0x1A1B33, 0x322B4D, 0x4C3D63, 0x665078, 0x8B70A0],
    accent:   [0x284029, 0x46663B, 0x73965A, 0x9CBF78, 0xCBE3A8], // Moss green
    glow:     RAMPS.CYAN,                                        // Cyan highlights
    light:    RAMPS.FIRE_ORANGE,                                 // Torches
    danger:   RAMPS.HAZARD_RED,
    farHaze:  compressTones([0x101326, 0x192342, 0x322B4D, 0x45445F, 0x665078], 0x141B36, 0.42),
    midHaze:  compressTones([0x141930, 0x232947, 0x3B3957, 0x54486E, 0x6E5D85], 0x192342, 0.22),
  },
  MagmaDepths: {
    id: 'MagmaDepths',
    prefix: 'Magma',
    folder: 'MagmaDepths',
    bgDeep:   0x140C10,
    bgShadow: 0x241314,
    haze:     0x361816,
    stone:    [0x1A1113, 0x2E1B18, 0x4A2B24, 0x6E4236, 0x94614F], // Charcoal & dark brown
    atmo:     [0x241012, 0x421917, 0x6B261C, 0x99381E, 0xC95122],
    accent:   [0x6E1B12, 0xB83214, 0xE85D24, 0xFFA229, 0xFFE45E], // Lava orange -> bright yellow
    glow:     [0x80151C, 0xCC242E, 0xFF4242, 0xFF9B38, 0xFFF08A], // Red/yellow magma glow
    light:    RAMPS.FIRE_ORANGE,
    danger:   RAMPS.HAZARD_RED,
    farHaze:  compressTones([0x140C10, 0x241314, 0x421917, 0x6B261C, 0x99381E], 0x261214, 0.40),
    midHaze:  compressTones([0x1A1113, 0x2E1B18, 0x4A2B24, 0x6E3526, 0x9C4426], 0x241314, 0.20),
  },
  FrozenAbyss: {
    id: 'FrozenAbyss',
    prefix: 'Frozen',
    folder: 'FrozenAbyss',
    bgDeep:   0x0D162B,
    bgShadow: 0x16294A,
    haze:     0x1E3A63,
    stone:    [0x15203B, 0x25385E, 0x3B5985, 0x5A84B0, 0x8EB8DC], // Dark blue -> ice rock
    atmo:     [0x1C1A38, 0x2F2954, 0x473D73, 0x655A96, 0x8C82BD], // Muted violet shadows
    accent:   [0x21527A, 0x3C82B0, 0x62B7DB, 0x9BE4F5, 0xE6FAFF], // Ice blue -> pale cyan -> blue-white
    glow:     [0x2B6A94, 0x52A8D4, 0x8FE3FA, 0xC9F6FF, 0xF2FDFF], // Blue-white highlights
    light:    [0x2B6A94, 0x52A8D4, 0x8FE3FA, 0xC9F6FF, 0xF2FDFF],
    danger:   RAMPS.HAZARD_RED,
    farHaze:  compressTones([0x0D162B, 0x16294A, 0x2F2954, 0x3B5985, 0x5A84B0], 0x16294A, 0.42),
    midHaze:  compressTones([0x13203B, 0x21355C, 0x364D7A, 0x4E6E9C, 0x769BC4], 0x16294A, 0.20),
  },
  AncientRuins: {
    id: 'AncientRuins',
    prefix: 'Ruins',
    folder: 'AncientRuins',
    bgDeep:   0x171024,
    bgShadow: 0x261B38,
    haze:     0x322547,
    stone:    [0x221C30, 0x383247, 0x544E63, 0x756F85, 0x9E98AD], // Dark purple -> grey stone
    atmo:     [0x241838, 0x3D2B59, 0x5A437A, 0x7D639E, 0xA68CC7],
    accent:   [0x4A3B1E, 0x786232, 0xA68B4B, 0xCFB572, 0xF0DFAA], // Desaturated gold
    glow:     [0x1A4247, 0x2D6B6E, 0x4A8E8C, 0x75BDB8, 0xB8EBE6], // Muted turquoise
    light:    [0x663014, 0xB85E1E, 0xEB9534, 0xFFCC66, 0xFFF3BA], // Warm torchlight
    danger:   RAMPS.HAZARD_RED,
    farHaze:  compressTones([0x171024, 0x261B38, 0x3D2B59, 0x544E63, 0x786232], 0x261B38, 0.42),
    midHaze:  compressTones([0x1D162B, 0x302642, 0x483F59, 0x635A75, 0x857A96], 0x261B38, 0.22),
  },
});

export const BIOME_LIST = Object.values(BIOMES);

/** Build a Pixel-Core compatible WebGL2 palette (<= 256 colors) for a given biome + gameplay actors */
export function buildBiomeWebGLPalette(biome) {
  return buildPalette({
    ramps: [
      [INK, biome.bgDeep, biome.bgShadow],
      biome.stone,
      biome.atmo,
      biome.accent,
      biome.glow,
      biome.light,
      RAMPS.SCARF_RED,
      RAMPS.HAZARD_RED,
      RAMPS.GOLD,
      RAMPS.CYAN,
      RAMPS.PLAYER_HELM,
      RAMPS.PLAYER_SUIT,
      RAMPS.SLIME_PURP,
      RAMPS.STEEL,
      RAMPS.UI_LAVENDER,
    ],
    extra: [PURE_WHITE, WARM_WHITE, COOL_WHITE, ...Object.values(ART_BIBLE_HEX)],
  });
}

/** Build a Pixel-Core ramp stepper for a biome */
export function biomeStepper(biome) {
  return createStepper([
    biome.stone,
    biome.atmo,
    biome.accent,
    biome.glow,
    biome.light,
    RAMPS.STEEL,
    RAMPS.DARK_METAL,
    RAMPS.GOLD,
    RAMPS.CYAN,
    RAMPS.HAZARD_RED,
    RAMPS.SCARF_RED,
    RAMPS.ACID_GREEN,
    RAMPS.FIRE_ORANGE,
  ]);
}

/** Helper to generate an extra ramp via Pixel-Core's Oklab rampFrom */
export { rampFrom };
