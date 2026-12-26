// @ts-check
// Incremental Batch 02b: 3 Biome Gatekeeper Mini-Bosses (48x48 @ 16 PPU -> 3x3 world units)
// + 1 Mystery Weapon Trial Crate Pickup (16x16, 4 frames).
// Strictly adheres to Art Bible v1.0 palettes, INK outline, crisp silhouettes, and readable stomp crowns.

import { createSpriteBuf, writeStrip, INK, RAMPS } from '../lib/canvas.mjs';
import { PURE_WHITE, BIOMES } from '../lib/palettes.mjs';

function makeHurtOverlay(baseSprite, flashCol) {
  const s = createSpriteBuf(baseSprite.w, baseSprite.h);
  for (let y = 0; y < baseSprite.h; y++) {
    for (let x = 0; x < baseSprite.w; x++) {
      if (!baseSprite.pb.has(x, y)) continue;
      const i = (y * baseSprite.w + x) * 4;
      const r = baseSprite.pb.albedo[i];
      const g = baseSprite.pb.albedo[i + 1];
      const b = baseSprite.pb.albedo[i + 2];
      const col = (r << 16) | (g << 8) | b;
      if (col === INK) s.px(x, y, INK);
      else s.px(x, y, flashCol);
    }
  }
  return s;
}

// ---- 1. CAVERN BROODMOTHER (48x48): Giant armored slime matriarch with cyan stomp-crown -------

function drawBroodmother(phase, attackStage = 0) {
  const s = createSpriteBuf(48, 48);
  const SP = RAMPS.SLIME_PURP;
  const CY = RAMPS.CYAN;
  const GD = RAMPS.GOLD;
  const HR = RAMPS.HAZARD_RED;
  const bob = phase % 2 === 0 ? 0 : 1;
  const cx = 24;
  const cy = 27 + bob;

  // Lower undulating gel tendrils / side pods
  const tentOffset = phase % 2 === 0 ? -1 : 1;
  s.ellipse(10, cy + 7 + tentOffset, 6, 4, SP[1]);
  s.ellipse(38, cy + 7 - tentOffset, 6, 4, SP[1]);
  s.ellipse(10, cy + 6 + tentOffset, 4, 2.5, SP[2]);
  s.ellipse(38, cy + 6 - tentOffset, 4, 2.5, SP[2]);

  // Main towering royal slime dome
  const rx = attackStage === 2 ? 17.5 : 16;
  const ry = attackStage === 2 ? 12.5 : 13.5;
  s.ellipse(cx, cy, rx, ry, SP[1]);
  s.ellipse(cx - 1, cy - 1.5, rx * 0.88, ry * 0.84, SP[2]);
  s.ellipse(cx - 3, cy - 3.5, rx * 0.56, ry * 0.50, SP[3]);

  // Specular droplets
  s.rect(14, cy - 8, 3, 2, SP[4]);
  s.px(15, cy - 8, PURE_WHITE);

  // Armored side mandible plates
  s.rect(8, cy + 1, 5, 6, RAMPS.BUG_CARAPACE[1]);
  s.vline(9, cy + 2, cy + 5, RAMPS.BUG_CARAPACE[3]);
  s.rect(35, cy + 1, 5, 6, RAMPS.BUG_CARAPACE[1]);
  s.vline(38, cy + 2, cy + 5, RAMPS.BUG_CARAPACE[3]);

  // Glowing Crown Weakpoint on top (signals STOMPABLE target cleanly!)
  const crownY = cy - 14;
  s.rect(18, crownY + 2, 12, 4, GD[1]);
  s.hline(19, 28, crownY + 2, GD[3]);
  // 3 crystal crown spires
  s.rect(22, crownY - 4, 4, 7, CY[2]);
  s.rect(23, crownY - 5, 2, 6, CY[4]);
  s.px(23, crownY - 5, PURE_WHITE);
  s.rect(17, crownY - 1, 3, 4, CY[2]);
  s.px(18, crownY - 1, CY[4]);
  s.rect(28, crownY - 1, 3, 4, CY[2]);
  s.px(29, crownY - 1, CY[4]);

  // 3 fierce glowing eyes
  const eyeCol = attackStage > 0 ? HR[3] : CY[4];
  const eyeCore = attackStage === 2 ? PURE_WHITE : (attackStage === 1 ? HR[4] : PURE_WHITE);
  s.rect(15, cy - 2, 4, 3, eyeCol);
  s.px(16, cy - 1, eyeCore);
  s.rect(22, cy - 4, 4, 4, eyeCol);
  s.rect(23, cy - 3, 2, 2, eyeCore);
  s.rect(29, cy - 2, 4, 3, eyeCol);
  s.px(30, cy - 1, eyeCore);

  // Mouth / spore maw
  if (attackStage === 0) {
    s.rect(19, cy + 4, 10, 3, INK);
    s.px(20, cy + 4, PURE_WHITE);
    s.px(24, cy + 4, PURE_WHITE);
    s.px(27, cy + 4, PURE_WHITE);
  } else {
    s.ellipse(cx, cy + 6, 6.5, 3.8, INK);
    s.ellipse(cx, cy + 6, 4.2, 2.2, attackStage === 2 ? HR[4] : HR[2]);
    if (attackStage === 2) s.rect(22, cy + 5, 4, 2, PURE_WHITE);
  }

  s.outline(INK);
  return s;
}

// ---- 2. MAGMA CORE TURRET (48x48): Obsidian-steel volcanic juggernaut with molten core --------

function drawMagmaTurret(phase, attackStage = 0) {
  const s = createSpriteBuf(48, 48);
  const DM = RAMPS.DARK_METAL;
  const ST = RAMPS.STEEL;
  const FO = RAMPS.FIRE_ORANGE;
  const HR = RAMPS.HAZARD_RED;
  const GD = RAMPS.GOLD;
  const bob = phase % 2 === 0 ? 0 : 1;
  const cx = 24;
  const cy = 24 + bob;

  // Dual heavy side plasma cannons
  const barrelDrop = attackStage === 2 ? 2 : 0;
  s.rect(4, cy - 4 + barrelDrop, 7, 13, DM[1]);
  s.rect(5, cy - 3 + barrelDrop, 4, 10, ST[2]);
  s.vline(5, cy - 2 + barrelDrop, cy + 5 + barrelDrop, ST[4]);
  s.rect(5, cy + 8 + barrelDrop, 5, 3, attackStage > 0 ? FO[3] : FO[1]);
  if (attackStage === 2) s.rect(6, cy + 10 + barrelDrop, 3, 2, PURE_WHITE);

  s.rect(37, cy - 4 + barrelDrop, 7, 13, DM[1]);
  s.rect(39, cy - 3 + barrelDrop, 4, 10, ST[2]);
  s.vline(42, cy - 2 + barrelDrop, cy + 5 + barrelDrop, ST[3]);
  s.rect(38, cy + 8 + barrelDrop, 5, 3, attackStage > 0 ? FO[3] : FO[1]);
  if (attackStage === 2) s.rect(39, cy + 10 + barrelDrop, 3, 2, PURE_WHITE);

  // Connecting armor struts
  s.rect(10, cy - 2, 4, 6, DM[2]);
  s.rect(34, cy - 2, 4, 6, DM[2]);

  // Main hexagonal obsidian turret chassis
  s.ellipse(cx, cy, 13.5, 12.5, DM[1]);
  s.rect(12, cy - 9, 24, 18, DM[2]);
  // Bevel highlight top-left
  s.hline(14, 33, cy - 10, ST[3]);
  s.hline(13, 32, cy - 9, ST[2]);
  s.vline(12, cy - 8, cy + 7, ST[3]);
  s.vline(35, cy - 8, cy + 7, DM[1]);

  // Top glowing golden exhaust hatch (stomp target!)
  s.rect(17, cy - 14, 14, 4, GD[2]);
  s.hline(18, 29, cy - 14, GD[4]);
  s.rect(20, cy - 16, 8, 3, FO[3]);
  s.hline(21, 26, cy - 16, PURE_WHITE);

  // Recessed core chamber
  s.ellipse(cx, cy, 8.2, 7.2, DM[0]);
  const corePulse = (phase % 4 === 1 || phase % 4 === 2) ? 1 : 0;
  const rCore = (attackStage === 2 ? 7.2 : 5.5) + corePulse * 0.5;
  s.ellipse(cx, cy, rCore, rCore * 0.85, attackStage > 0 ? HR[3] : FO[2]);
  s.ellipse(cx, cy, rCore * 0.65, rCore * 0.58, FO[3]);
  s.ellipse(cx, cy, rCore * 0.35, rCore * 0.32, attackStage === 2 ? PURE_WHITE : FO[4]);

  // Bottom thruster flames
  const flameH = 3 + (phase % 2) * 2;
  s.rect(16, cy + 11, 4, flameH, FO[2]);
  s.rect(17, cy + 11, 2, Math.max(2, flameH - 1), FO[4]);
  s.rect(28, cy + 11, 4, flameH, FO[2]);
  s.rect(29, cy + 11, 2, Math.max(2, flameH - 1), FO[4]);

  s.outline(INK);
  return s;
}

// ---- 3. FROST STALKER ALPHA (48x48): Horned glacier apex beast with crystal mane --------------

function drawFrostStalker(phase, attackStage = 0) {
  const s = createSpriteBuf(48, 48);
  const ICE = BIOMES.FrozenAbyss.accent;
  const STO = BIOMES.FrozenAbyss.stone;
  const HV = RAMPS.HUNTER_VOID;
  const HR = RAMPS.HAZARD_RED;
  const bob = phase % 2 === 0 ? 0 : 1;
  const cx = 24;
  const cy = 25 + bob;

  // Sweeping jagged ice wings / crystal mane
  const wingDy = phase % 2 === 0 ? -2 : 2;
  for (let side of [-1, 1]) {
    const xBase = cx + side * 10;
    s.rect(side < 0 ? xBase - 11 : xBase, cy - 6 + wingDy, 11, 5, ICE[1]);
    s.rect(side < 0 ? xBase - 10 : xBase + 1, cy - 7 + wingDy, 9, 3, ICE[3]);
    s.rect(side < 0 ? xBase - 8 : xBase + 1, cy + wingDy, 8, 4, STO[2]);
    s.px(side < 0 ? xBase - 11 : xBase + 10, cy - 7 + wingDy, PURE_WHITE);
  }

  // Massive jagged ice horns framing a stomp-vulnerable glowing ice crest
  s.rect(11, cy - 17, 4, 8, ICE[2]);
  s.rect(12, cy - 18, 2, 7, ICE[4]);
  s.rect(33, cy - 17, 4, 8, ICE[2]);
  s.rect(34, cy - 18, 2, 7, ICE[4]);

  // Top radiant cyan/white apex crest (signals stomp target)
  s.rect(20, cy - 15, 8, 5, ICE[3]);
  s.rect(22, cy - 17, 4, 6, ICE[4]);
  s.rect(23, cy - 17, 2, 3, PURE_WHITE);

  // Dark void-frost torso & fierce head
  s.ellipse(cx, cy + 2, 11.5, 11.5, HV[1]);
  s.ellipse(cx, cy - 1, 10.2, 9.2, STO[1]);
  s.ellipse(cx - 1, cy - 3, 8.2, 6.2, STO[2]);
  s.hline(17, 30, cy - 9, ICE[3]);

  // Glowing crimson hunter eyes (menacing telegraph on attack!)
  const eyeCol = attackStage > 0 ? HR[3] : HR[2];
  s.rect(15, cy - 3, 5, 3, eyeCol);
  s.rect(16, cy - 2, 3, 2, attackStage === 2 ? PURE_WHITE : HR[4]);
  s.rect(28, cy - 3, 5, 3, eyeCol);
  s.rect(29, cy - 2, 3, 2, attackStage === 2 ? PURE_WHITE : HR[4]);

  // Jagged ice fangs & roaring maw
  s.rect(18, cy + 3, 12, attackStage > 0 ? 6 : 4, INK);
  if (attackStage > 0) {
    s.rect(20, cy + 5, 8, 3, HR[3]);
    if (attackStage === 2) s.rect(22, cy + 6, 4, 2, PURE_WHITE);
  }
  s.rect(19, cy + 3, 2, 3, PURE_WHITE);
  s.rect(23, cy + 3, 2, 2, ICE[4]);
  s.rect(27, cy + 3, 2, 3, PURE_WHITE);

  // Lower slashing ice claws
  const clawDrop = attackStage === 2 ? 3 : 0;
  s.rect(12, cy + 10 + clawDrop, 4, 6, ICE[2]);
  s.px(13, cy + 15 + clawDrop, PURE_WHITE);
  s.rect(32, cy + 10 + clawDrop, 4, 6, ICE[2]);
  s.px(34, cy + 15 + clawDrop, PURE_WHITE);

  s.outline(INK);
  return s;
}

// ---- 4. WEAPON TRIAL CRATE PICKUP (16x16, 4 frames): Cyan/gold mystery weapon drop ------------

function drawWeaponTrialCrate(frameIdx) {
  const s = createSpriteBuf(16, 16);
  const GD = RAMPS.GOLD;
  const CY = RAMPS.CYAN;
  const DM = RAMPS.DARK_METAL;
  const pulse = frameIdx === 1 || frameIdx === 2;

  // Outer armored dark-metal crate frame
  s.rect(2, 2, 12, 12, DM[1]);
  s.rect(3, 3, 10, 10, DM[2]);
  // Gold corner rivets & trim
  s.rect(2, 2, 3, 3, GD[3]);
  s.rect(11, 2, 3, 3, GD[3]);
  s.rect(2, 11, 3, 3, GD[2]);
  s.rect(11, 11, 3, 3, GD[2]);
  s.px(2, 2, GD[4]);
  s.px(13, 2, GD[4]);

  // Glowing cyan energy core & "?" / star emblem
  const coreCol = pulse ? CY[4] : CY[3];
  s.rect(5, 5, 6, 6, CY[1]);
  s.rect(6, 5, 4, 6, CY[2]);
  s.rect(5, 6, 6, 4, CY[2]);
  // Shimmering core star
  s.hline(6, 9, 7, coreCol);
  s.vline(7, 5, 10, coreCol);
  s.px(7, 7, PURE_WHITE);
  s.px(8, 7, pulse ? PURE_WHITE : CY[4]);
  if (frameIdx === 2) {
    s.px(4, 4, PURE_WHITE);
    s.px(11, 11, CY[4]);
  }
  s.outline(INK);
  return s;
}

/** @param {any[]} manifest */
export function generateBossesAndPickups(manifest) {
  const addBoss = (idPrefix, biome, drawFn, hurtFlash) => {
    const idleFrames = [0, 1, 2, 3].map((f) => drawFn(f, 0));
    const attackFrames = [0, 1, 2].map((st) => drawFn(st, st));
    const hurtFrames = [
      makeHurtOverlay(idleFrames[0], PURE_WHITE),
      makeHurtOverlay(idleFrames[1], hurtFlash),
    ];

    writeStrip(manifest, {
      id: `${idPrefix}_Idle`,
      relPath: `Enemies/${idPrefix}_Idle.png`,
      category: 'Enemy',
      biome,
      animation: 'Idle',
      notes: '48x48 biome warden mini-boss idle loop',
    }, idleFrames);
    writeStrip(manifest, {
      id: `${idPrefix}_Attack`,
      relPath: `Enemies/${idPrefix}_Attack.png`,
      category: 'Enemy',
      biome,
      animation: 'Attack',
      notes: '48x48 biome warden attack telegraph & burst',
    }, attackFrames);
    writeStrip(manifest, {
      id: `${idPrefix}_Hurt`,
      relPath: `Enemies/${idPrefix}_Hurt.png`,
      category: 'Enemy',
      biome,
      animation: 'Hurt',
      notes: '48x48 biome warden hit flash',
    }, hurtFrames);
  };

  addBoss('BOSS_CavernBroodmother', 'ForgottenCaverns', drawBroodmother, RAMPS.HAZARD_RED[3]);
  addBoss('BOSS_MagmaCoreTurret', 'MagmaDepths', drawMagmaTurret, RAMPS.FIRE_ORANGE[4]);
  addBoss('BOSS_FrostStalkerAlpha', 'FrozenAbyss', drawFrostStalker, RAMPS.CYAN[4]);

  const trialFrames = [0, 1, 2, 3].map((f) => drawWeaponTrialCrate(f));
  writeStrip(manifest, {
    id: 'PKP_WeaponTrial',
    relPath: 'Pickups/PKP_WeaponTrial.png',
    category: 'Pickup',
    biome: 'Universal',
    animation: 'Pulse',
    notes: '16x16 mystery weapon trial crate pickup',
  }, trialFrames);
}
