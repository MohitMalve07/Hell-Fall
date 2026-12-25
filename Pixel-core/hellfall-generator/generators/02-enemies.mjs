// @ts-check
// Batch 02: All 7 Enemies + Enemy Projectile (GDD §6, §8 + Art Bible §2, §5, §13).
// Slime (16x16), Bat (16x16), Drone (24x24 + 6x6 proj), Spinner (24x24),
// Armored Bug (32x32), Hunter (32x32), Ember Imp (16x16 for Magma Depths fire-based enemy).

import { createSpriteBuf, writeStrip, INK, RAMPS } from '../lib/canvas.mjs';
import { PURE_WHITE } from '../lib/palettes.mjs';

// ---- 1. SLIME (16x16, rounded purple body, bright eyes, squash-and-stretch) --------------------

function drawSlime(rx, ry, cy, eyeDy = 0, blink = false) {
  const s = createSpriteBuf(16, 16);
  const SP = RAMPS.SLIME_PURP;
  // Base rounded gel dome
  s.ellipse(8, cy, rx, ry, SP[2]);
  // Flat bottom contact
  const bot = Math.min(14, Math.round(cy + ry - 1));
  s.rect(Math.round(8 - rx + 1), bot - 1, Math.round(rx * 2 - 2), 2, SP[1]);
  // Inner core shadow on right/bottom
  s.ellipse(9.2, cy + 1, rx * 0.72, ry * 0.68, SP[1]);
  // Upper-left luminous gel lobe
  s.ellipse(7.2, cy - 0.8, rx * 0.72, ry * 0.65, SP[2]);
  s.ellipse(6.3, cy - 1.5, rx * 0.42, ry * 0.36, SP[3]);
  // Glossy specular pixels
  s.px(Math.round(8 - rx * 0.45), Math.round(cy - ry * 0.45), SP[4]);
  s.px(Math.round(8 - rx * 0.45) + 1, Math.round(cy - ry * 0.45), PURE_WHITE);
  // Bright glowing eyes (Art Bible §5 & §12: glowing enemy eyes!)
  const ey = Math.round(cy + eyeDy);
  if (!blink) {
    s.rect(5, ey, 2, 2, RAMPS.CYAN[4]);
    s.px(6, ey + 1, INK);
    s.rect(9, ey, 2, 2, RAMPS.CYAN[4]);
    s.px(10, ey + 1, INK);
  } else {
    s.hline(5, 6, ey + 1, RAMPS.CYAN[3]);
    s.hline(9, 10, ey + 1, RAMPS.CYAN[3]);
  }
  s.outline(INK);
  return s;
}

// ---- 2. BAT (16x16, dark purple, bright eyes, 2-frame wing beat) -------------------------------

function drawBat(wingsUp) {
  const s = createSpriteBuf(16, 16);
  const BP = RAMPS.BAT_PURP;
  const cy = wingsUp ? 9 : 7;
  // Wings
  if (wingsUp) {
    // Left wing swept high
    s.matrix([
      '.122....',
      '12321...',
      '122221..',
      '.122221.',
      '..11221.',
      '...1.1..',
    ], { '1': BP[1], '2': BP[2], '3': BP[3] }, 0, 2);
    // Right wing swept high (mirrored)
    s.matrix([
      '.122....',
      '12321...',
      '122221..',
      '.122221.',
      '..11221.',
      '...1.1..',
    ], { '1': BP[0], '2': BP[1], '3': BP[2] }, 8, 2, true);
  } else {
    // Wings swept downward
    s.matrix([
      '..1221..',
      '.123221.',
      '1222221.',
      '112112..',
      '1..1....',
    ], { '1': BP[1], '2': BP[2], '3': BP[3] }, 0, 7);
    s.matrix([
      '..1221..',
      '.123221.',
      '1222221.',
      '112112..',
      '1..1....',
    ], { '1': BP[0], '2': BP[1], '3': BP[2] }, 8, 7, true);
  }
  // Compact dark-purple head/body + pointed ears
  s.ellipse(8, cy, 3.2, 3.0, BP[2]);
  s.ellipse(7.5, cy - 0.5, 2.0, 2.0, BP[3]);
  // Pointed ears
  s.vline(6, cy - 4, cy - 2, BP[2]);
  s.px(6, cy - 4, BP[3]);
  s.vline(9, cy - 4, cy - 2, BP[1]);
  s.px(9, cy - 4, BP[2]);
  // Bright yellow/red eyes + tiny fangs
  s.px(6, cy, RAMPS.GOLD[4]);
  s.px(9, cy, RAMPS.GOLD[4]);
  s.px(7, cy + 2, PURE_WHITE);
  s.px(8, cy + 2, PURE_WHITE);
  s.outline(INK);
  return s;
}

// ---- 3. DRONE (24x24, metallic body, red central eye, mechanical attachments, attack cue) ------

function drawDrone(phase, attackStage = 0) {
  const s = createSpriteBuf(24, 24);
  const ST = RAMPS.STEEL;
  const DM = RAMPS.DARK_METAL;
  const HR = RAMPS.HAZARD_RED;
  const cy = 11 + (phase % 2);

  // Side mechanical stabilizer pods / wing attachments
  s.rect(2, cy - 3, 4, 6, DM[2]);
  s.vline(2, cy - 2, cy + 2, ST[3]);
  s.rect(18, cy - 3, 4, 6, DM[1]);
  s.vline(21, cy - 2, cy + 2, DM[3]);
  // Connector struts
  s.rect(5, cy - 1, 3, 2, ST[1]);
  s.rect(16, cy - 1, 3, 2, ST[1]);
  // Top antenna array
  s.vline(11, cy - 8, cy - 5, ST[2]);
  s.vline(12, cy - 7, cy - 5, ST[1]);
  s.px(11, cy - 8, attackStage > 0 ? HR[3] : RAMPS.CYAN[3]);

  // Main hexagonal armored metallic chassis
  s.ellipse(12, cy, 6.2, 5.5, ST[2]);
  s.rect(7, cy - 4, 10, 8, ST[2]);
  // Top-left bevel highlight
  s.hline(8, 15, cy - 5, ST[4]);
  s.hline(7, 14, cy - 4, ST[3]);
  s.vline(6, cy - 3, cy + 2, ST[3]);
  // Bottom-right shadow bevel
  s.hline(7, 16, cy + 4, DM[1]);
  s.vline(17, cy - 3, cy + 3, DM[1]);
  // Recessed dark optic housing
  s.rect(8, cy - 2, 8, 5, DM[0]);
  s.hline(9, 14, cy - 2, DM[1]);

  // Red central eye (glows brightly during attack cue!)
  if (attackStage === 0) {
    s.rect(10, cy - 1, 4, 3, HR[2]);
    s.rect(11, cy - 1, 2, 2, HR[3]);
    s.px(11, cy - 1, HR[4]);
  } else if (attackStage === 1) {
    // Charging telegraph
    s.ellipse(12, cy, 3.2, 2.5, HR[3]);
    s.rect(11, cy - 1, 2, 2, PURE_WHITE);
    s.px(9, cy, HR[4]); s.px(14, cy, HR[4]);
  } else {
    // Full firing flare + bottom emitter nozzle
    s.ellipse(12, cy, 3.6, 3.0, HR[3]);
    s.ellipse(12, cy, 2.0, 1.8, HR[4]);
    s.rect(11, cy - 1, 2, 2, PURE_WHITE);
  }

  // Bottom thruster / weapon barrel
  s.rect(10, cy + 5, 4, 2, DM[2]);
  const thrCol = attackStage === 2 ? HR[3] : (phase % 2 ? RAMPS.CYAN[3] : RAMPS.CYAN[4]);
  s.rect(11, cy + 7, 2, 2, thrCol);
  if (attackStage === 2) {
    s.px(11, cy + 9, PURE_WHITE);
    s.px(12, cy + 9, HR[4]);
  }
  s.outline(INK);
  return s;
}

// ---- 4. SPINNER (24x24, circular mechanical saw, rotating spikes, bright center) ---------------

function drawSpinner(frameIdx) {
  const s = createSpriteBuf(24, 24);
  const ST = RAMPS.STEEL;
  const DM = RAMPS.DARK_METAL;
  const cx = 12, cy = 12;
  const baseAngle = (frameIdx * Math.PI) / 8; // 22.5 deg steps across 4 frames (8 spikes -> seamless loop!)

  // 8 rotating metallic spikes
  for (let i = 0; i < 8; i++) {
    const a = baseAngle + (i * Math.PI) / 4;
    const ca = Math.cos(a), sa = Math.sin(a);
    const px = -sa, py = ca;
    const pts = [
      [cx + ca * 5.2 + px * 2.2, cy + sa * 5.2 + py * 2.2],
      [cx + ca * 10.6,           cy + sa * 10.6],
      [cx + ca * 5.2 - px * 2.2, cy + sa * 5.2 - py * 2.2],
    ];
    // Lit upper-left spikes brighter than bottom-right spikes
    const lit = (ca * -0.6 + sa * -0.8) > 0;
    s.pb.poly(pts, lit ? ST[3] : ST[2]);
    // Bright tip pixel + hazard red notch near base
    s.px(Math.round(cx + ca * 9.5), Math.round(cy + sa * 9.5), ST[4]);
    s.px(Math.round(cx + ca * 6.5), Math.round(cy + sa * 6.5), RAMPS.HAZARD_RED[3]);
  }

  // Circular steel rotor ring
  s.disc(cx, cy, 6.2, DM[2]);
  s.disc(cx, cy, 5.2, ST[2]);
  s.disc(cx - 0.7, cy - 0.7, 4.2, ST[3]);
  s.disc(cx, cy, 3.6, DM[1]);

  // Pulsing bright energy core (cyan/gold high contrast)
  const pulse = frameIdx % 2;
  s.disc(cx, cy, 2.7, pulse ? RAMPS.HAZARD_RED[3] : RAMPS.GOLD[3]);
  s.disc(cx, cy, 1.7, pulse ? RAMPS.GOLD[4] : PURE_WHITE);
  s.px(cx - 1, cy - 1, PURE_WHITE);

  s.outline(INK);
  return s;
}

// ---- 5. ARMORED BUG (32x32, multi-hit heavy carapace, gold trim, glowing eyes) -----------------

function drawArmoredBug(mode, phase) {
  const s = createSpriteBuf(32, 32);
  const BC = RAMPS.BUG_CARAPACE;
  const BG = RAMPS.BUG_GOLD;
  const HR = RAMPS.HAZARD_RED;
  const cy = mode === 'shell' ? 18 : 16 + (phase % 2 === 1 ? 1 : 0);

  // Heavy articulated legs (tucked in shell mode)
  if (mode !== 'shell') {
    const step = [0, 1, 0, -1][phase % 4];
    for (let side of [-1, 1]) {
      const lx = 16 + side * 9;
      s.rect(lx - 1, cy + 4 + step * side, 3, 5, BC[1]);
      s.rect(lx + side * 2 - 1, cy + 7 + step * side, 3, 3, BG[1]);
      const mx = 16 + side * 12;
      s.rect(mx - 1, cy + 2 - step * side, 3, 5, BC[0]);
      s.rect(mx + side - 1, cy + 6 - step * side, 2, 3, BG[2]);
    }
  } else {
    // Tucked armored underside clamps
    s.rect(6, cy + 5, 20, 3, BC[0]);
    s.hline(7, 24, cy + 7, BG[1]);
  }

  // Massive segmented dome carapace
  s.ellipse(16, cy - 1, 11.5, 8.5, BC[1]);
  s.ellipse(15.5, cy - 2, 10.5, 7.5, BC[2]);
  s.ellipse(14.5, cy - 3.2, 8.5, 5.5, BC[3]);

  // Armor segment ridge bands with gold rivets
  for (let sx of [10, 16, 22]) {
    s.vline(sx, cy - 8, cy + 4, BC[0]);
    s.vline(sx - 1, cy - 7, cy + 3, BG[2]);
    s.px(sx - 1, cy - 5, BG[4]);
  }
  // Crest spine along top
  s.rect(13, cy - 10, 6, 3, BG[2]);
  s.rect(14, cy - 11, 4, 2, BG[3]);
  s.px(14, cy - 11, BG[4]);
  // Forward armored brow & mandibles
  s.rect(7, cy + 2, 18, 4, BC[1]);
  s.hline(8, 23, cy + 2, BG[3]);
  // Twin curved pincers
  s.rect(7, cy + 5, 3, 4, BG[2]); s.px(8, cy + 8, BG[4]);
  s.rect(22, cy + 5, 3, 4, BG[2]); s.px(23, cy + 8, BG[4]);

  // Glowing angry slit eyes under heavy armored brow
  s.rect(10, cy + 3, 4, 2, HR[3]); s.px(11, cy + 3, PURE_WHITE);
  s.rect(18, cy + 3, 4, 2, HR[3]); s.px(19, cy + 3, PURE_WHITE);

  // Sweeping metallic specular glint in shell mode (communicates armor!)
  if (mode === 'shell') {
    const gx = 9 + phase * 6;
    for (let dy = -6; dy <= 3; dy++) {
      const px = gx + Math.round(dy * 0.6);
      if (s.pb.has(px, cy + dy)) s.px(px, cy + dy, PURE_WHITE);
      if (s.pb.has(px + 1, cy + dy)) s.px(px + 1, cy + dy, BG[4]);
    }
  }
  // Glowing impact cracks in hurt mode
  if (mode === 'hurt') {
    s.line?.(13, cy - 6, 17, cy, HR[3]);
    s.px(14, cy - 5, HR[4]); s.px(15, cy - 4, PURE_WHITE); s.px(16, cy - 3, HR[3]);
    s.px(16, cy - 2, PURE_WHITE); s.px(15, cy - 1, HR[3]);
  }

  s.outline(INK);
  return s;
}

// ---- 6. HUNTER (32x32, aggressive pursuer — sleek horned shadow-wraith with crimson eyes & claws)

function drawHunter(lunge, phase) {
  const s = createSpriteBuf(32, 32);
  const HV = RAMPS.HUNTER_VOID;
  const HR = RAMPS.HAZARD_RED;
  const ST = RAMPS.STEEL;
  const bob = [0, -1, 0, 1][phase % 4];
  const cy = (lunge ? 15 : 14) + bob;

  // Trailing tattered shadow tendrils / wraith mantle
  const wave = [0, 1, 0, -1][phase % 4];
  for (let i = 0; i < 5; i++) {
    const tx = 8 + i * 4;
    const len = (i === 2 ? 10 : i === 1 || i === 3 ? 8 : 6) + ((i + phase) % 2);
    s.rect(tx - 1, cy + 3, 3, len, i % 2 ? HV[1] : HV[2]);
    s.px(tx + wave, cy + 3 + len, HV[3]);
  }

  // Broad hunched predatory shoulders & armored chest
  s.ellipse(16, cy, 9.5, 6.5, HV[1]);
  s.ellipse(16, cy - 1, 8.2, 5.2, HV[2]);
  // Crimson energy ribcage core
  s.rect(14, cy - 1, 4, 4, HR[2]);
  s.rect(15, cy, 2, 2, HR[3]);
  s.px(15, cy, HR[4]);

  // Horned predatory skull/hood
  s.ellipse(16, cy - 5, 5.5, 4.8, HV[2]);
  s.ellipse(15.5, cy - 6, 4.0, 3.2, HV[3]);
  // Swept horns
  s.rect(8, cy - 10, 3, 4, ST[2]); s.px(8, cy - 11, ST[4]);
  s.rect(21, cy - 10, 3, 4, ST[2]); s.px(23, cy - 11, ST[4]);
  // Dark cowl mask + blazing red predator eyes
  s.rect(12, cy - 6, 8, 4, HV[0]);
  s.rect(12, cy - 5, 3, 2, HR[3]); s.px(13, cy - 5, PURE_WHITE);
  s.rect(17, cy - 5, 3, 2, HR[3]); s.px(18, cy - 5, PURE_WHITE);

  // Twin razor scythe claws (reaching forward aggressively in lunge!)
  const reach = lunge ? [1, 3, 5, 2][phase % 4] : [0, 1, 0, -1][phase % 4];
  // Left claw
  s.rect(4, cy - 1 + reach, 4, 4, HV[2]);
  s.rect(3, cy + 3 + reach, 3, 5, ST[3]);
  s.vline(3, cy + 4 + reach, cy + 8 + reach, ST[4]);
  s.px(4, cy + 8 + reach, HR[3]);
  // Right claw
  s.rect(24, cy - 1 + reach, 4, 4, HV[2]);
  s.rect(26, cy + 3 + reach, 3, 5, ST[3]);
  s.vline(28, cy + 4 + reach, cy + 8 + reach, ST[4]);
  s.px(27, cy + 8 + reach, HR[3]);

  if (lunge && phase === 2) {
    // High-contrast red slash telegraph arc under claws!
    s.hline(5, 26, cy + 10, HR[3]);
    s.hline(8, 23, cy + 11, HR[4]);
    s.hline(12, 19, cy + 11, PURE_WHITE);
  }

  s.outline(INK);
  return s;
}

// ---- 7. EMBER IMP (16x16, Magma Depths fire-based enemy — GDD §8) ------------------------------

function drawEmberImp(attack, phase) {
  const s = createSpriteBuf(16, 16);
  const FO = RAMPS.FIRE_ORANGE;
  const cy = 9 + (phase % 2);
  // Flickering flame crown
  const fl = [0, 1, -1][phase % 3];
  s.rect(6 + fl, 2, 4, 4, FO[2]);
  s.rect(7 + fl, 1, 2, 3, FO[3]);
  s.px(7 + fl, 1, FO[4]);
  // Fiery orb body with charred obsidian horns
  s.ellipse(8, cy, 4.5, 4.2, FO[1]);
  s.ellipse(8, cy - 0.5, 3.6, 3.3, FO[2]);
  s.ellipse(7.5, cy - 1, 2.5, 2.2, FO[3]);
  if (attack && phase >= 1) s.disc(8, cy, 2.0, FO[4]);
  // Tiny obsidian horns
  s.rect(4, cy - 4, 2, 2, RAMPS.DARK_METAL[1]);
  s.rect(10, cy - 4, 2, 2, RAMPS.DARK_METAL[1]);
  // Blazing white-yellow eyes
  s.rect(5, cy - 1, 2, 2, PURE_WHITE);
  s.rect(9, cy - 1, 2, 2, PURE_WHITE);
  if (attack && phase === 2) {
    // Glowing mouth ember telegraph
    s.rect(7, cy + 2, 2, 2, PURE_WHITE);
  }
  s.outline(INK);
  return s;
}

export function generateEnemies(manifest) {
  const dir = 'Enemies';

  // 1. Slime (16x16)
  writeStrip(manifest, {
    id: 'ENM_Slime_Idle', relPath: `${dir}/ENM_Slime_Idle.png`, category: 'Enemy', biome: 'ForgottenCaverns',
    pivot: 'bottom_center', notes: 'Slime idle pulse (2f, 16x16)',
  }, [
    drawSlime(5.8, 4.8, 10.2, 0, false),
    drawSlime(6.2, 4.4, 10.6, 0.4, false),
  ]);

  writeStrip(manifest, {
    id: 'ENM_Slime_Move', relPath: `${dir}/ENM_Slime_Move.png`, category: 'Enemy', biome: 'ForgottenCaverns',
    pivot: 'bottom_center', notes: 'Slime squash-and-stretch crawl/hop (3f, 16x16)',
  }, [
    drawSlime(6.4, 4.0, 11.0, 0.5, false),
    drawSlime(5.0, 5.8, 8.8, -0.5, false),
    drawSlime(6.0, 4.6, 10.4, 0, false),
  ]);

  const slimeHurt0 = drawSlime(6.2, 4.2, 10.6, 0, true);
  slimeHurt0.flash(PURE_WHITE, RAMPS.HAZARD_RED[3]);
  writeStrip(manifest, {
    id: 'ENM_Slime_Hurt', relPath: `${dir}/ENM_Slime_Hurt.png`, category: 'Enemy', biome: 'ForgottenCaverns',
    pivot: 'bottom_center', notes: 'Slime damage flash (2f, 16x16)',
  }, [slimeHurt0, drawSlime(6.2, 4.2, 10.6, 0, true)]);

  // 2. Bat (16x16)
  writeStrip(manifest, {
    id: 'ENM_Bat_Fly', relPath: `${dir}/ENM_Bat_Fly.png`, category: 'Enemy', biome: 'ForgottenCaverns',
    pivot: 'center', notes: 'Bat 2-frame horizontal wing flap (Art Bible §5, 16x16)',
  }, [drawBat(true), drawBat(false)]);

  const batHurt0 = drawBat(true);
  batHurt0.flash(PURE_WHITE, RAMPS.HAZARD_RED[3]);
  writeStrip(manifest, {
    id: 'ENM_Bat_Hurt', relPath: `${dir}/ENM_Bat_Hurt.png`, category: 'Enemy', biome: 'ForgottenCaverns',
    pivot: 'center', notes: 'Bat damage flash (2f, 16x16)',
  }, [batHurt0, drawBat(false)]);

  // 3. Drone (24x24) + Drone Projectile (6x6)
  writeStrip(manifest, {
    id: 'ENM_Drone_Idle', relPath: `${dir}/ENM_Drone_Idle.png`, category: 'Enemy', biome: 'Shared',
    pivot: 'center', notes: 'Drone metallic hover & central red eye (2f, 24x24)',
  }, [drawDrone(0, 0), drawDrone(1, 0)]);

  writeStrip(manifest, {
    id: 'ENM_Drone_Attack', relPath: `${dir}/ENM_Drone_Attack.png`, category: 'Enemy', biome: 'Shared',
    pivot: 'center', notes: 'Drone glowing attack charge & firing cue (3f, 24x24)',
  }, [drawDrone(0, 0), drawDrone(1, 1), drawDrone(0, 2)]);

  const droneHurt0 = drawDrone(0, 0);
  droneHurt0.flash(PURE_WHITE, RAMPS.HAZARD_RED[3]);
  writeStrip(manifest, {
    id: 'ENM_Drone_Hurt', relPath: `${dir}/ENM_Drone_Hurt.png`, category: 'Enemy', biome: 'Shared',
    pivot: 'center', notes: 'Drone damage flash (2f, 24x24)',
  }, [droneHurt0, drawDrone(1, 0)]);

  // Drone projectile (6x6, 2 frames)
  const dp0 = createSpriteBuf(6, 6);
  dp0.disc(3, 3, 2.3, RAMPS.HAZARD_RED[2]);
  dp0.disc(3, 3, 1.4, RAMPS.HAZARD_RED[3]);
  dp0.rect(2, 2, 2, 2, PURE_WHITE);
  const dp1 = createSpriteBuf(6, 6);
  dp1.disc(3, 3, 2.5, RAMPS.HAZARD_RED[3]);
  dp1.disc(3, 3, 1.5, RAMPS.HAZARD_RED[4]);
  dp1.px(3, 3, PURE_WHITE);
  writeStrip(manifest, {
    id: 'PROJ_Enemy_Drone', relPath: `${dir}/PROJ_Enemy_Drone.png`, category: 'Enemy', biome: 'Shared',
    pivot: 'center', notes: 'Enemy Drone tracking/fired plasma projectile (2f, 6x6)',
  }, [dp0, dp1]);

  // 4. Spinner (24x24)
  writeStrip(manifest, {
    id: 'ENM_Spinner_Spin', relPath: `${dir}/ENM_Spinner_Spin.png`, category: 'Enemy', biome: 'Shared',
    pivot: 'center', notes: 'Circular mechanical spinner with rotating spikes & bright core (4f, 24x24)',
  }, [drawSpinner(0), drawSpinner(1), drawSpinner(2), drawSpinner(3)]);

  const spinHurt0 = drawSpinner(0);
  spinHurt0.flash(PURE_WHITE, RAMPS.HAZARD_RED[3]);
  writeStrip(manifest, {
    id: 'ENM_Spinner_Hurt', relPath: `${dir}/ENM_Spinner_Hurt.png`, category: 'Enemy', biome: 'Shared',
    pivot: 'center', notes: 'Spinner damage flash (2f, 24x24)',
  }, [spinHurt0, drawSpinner(2)]);

  // 5. Armored Bug (32x32)
  writeStrip(manifest, {
    id: 'ENM_ArmoredBug_Move', relPath: `${dir}/ENM_ArmoredBug_Move.png`, category: 'Enemy', biome: 'AncientRuins',
    pivot: 'bottom_center', notes: 'Heavy multi-hit armored bug scuttle (4f, 32x32)',
  }, [drawArmoredBug('move', 0), drawArmoredBug('move', 1), drawArmoredBug('move', 2), drawArmoredBug('move', 3)]);

  writeStrip(manifest, {
    id: 'ENM_ArmoredBug_Shell', relPath: `${dir}/ENM_ArmoredBug_Shell.png`, category: 'Enemy', biome: 'AncientRuins',
    pivot: 'bottom_center', notes: 'Armored carapace braced defense with metallic glint (3f, 32x32)',
  }, [drawArmoredBug('shell', 0), drawArmoredBug('shell', 1), drawArmoredBug('shell', 2)]);

  const bugHurt0 = drawArmoredBug('hurt', 0);
  bugHurt0.flash(PURE_WHITE, RAMPS.HAZARD_RED[3]);
  writeStrip(manifest, {
    id: 'ENM_ArmoredBug_Hurt', relPath: `${dir}/ENM_ArmoredBug_Hurt.png`, category: 'Enemy', biome: 'AncientRuins',
    pivot: 'bottom_center', notes: 'Armored bug hit flash and carapace crack (2f, 32x32)',
  }, [bugHurt0, drawArmoredBug('hurt', 1)]);

  // 6. Hunter (32x32)
  writeStrip(manifest, {
    id: 'ENM_Hunter_Chase', relPath: `${dir}/ENM_Hunter_Chase.png`, category: 'Enemy', biome: 'Shared',
    pivot: 'center', notes: 'Aggressive pursuer stalk/chase loop (4f, 32x32)',
  }, [drawHunter(false, 0), drawHunter(false, 1), drawHunter(false, 2), drawHunter(false, 3)]);

  writeStrip(manifest, {
    id: 'ENM_Hunter_Lunge', relPath: `${dir}/ENM_Hunter_Lunge.png`, category: 'Enemy', biome: 'Shared',
    pivot: 'center', notes: 'Hunter aggressive lunge & razor claw slash telegraph (4f, 32x32)',
  }, [drawHunter(true, 0), drawHunter(true, 1), drawHunter(true, 2), drawHunter(true, 3)]);

  const huntHurt0 = drawHunter(false, 0);
  huntHurt0.flash(PURE_WHITE, RAMPS.HAZARD_RED[3]);
  writeStrip(manifest, {
    id: 'ENM_Hunter_Hurt', relPath: `${dir}/ENM_Hunter_Hurt.png`, category: 'Enemy', biome: 'Shared',
    pivot: 'center', notes: 'Hunter damage flash (2f, 32x32)',
  }, [huntHurt0, drawHunter(false, 2)]);

  // 7. Ember Imp (16x16 — Magma Depths fire-based enemy per GDD §8)
  writeStrip(manifest, {
    id: 'ENM_EmberImp_Fly', relPath: `${dir}/ENM_EmberImp_Fly.png`, category: 'Enemy', biome: 'MagmaDepths',
    pivot: 'center', notes: 'Magma Depths fire-based enemy hovering flame loop (3f, 16x16)',
  }, [drawEmberImp(false, 0), drawEmberImp(false, 1), drawEmberImp(false, 2)]);

  writeStrip(manifest, {
    id: 'ENM_EmberImp_Attack', relPath: `${dir}/ENM_EmberImp_Attack.png`, category: 'Enemy', biome: 'MagmaDepths',
    pivot: 'center', notes: 'Ember Imp flame flare attack telegraph (3f, 16x16)',
  }, [drawEmberImp(true, 0), drawEmberImp(true, 1), drawEmberImp(true, 2)]);

  const impHurt0 = drawEmberImp(false, 0);
  impHurt0.flash(PURE_WHITE, RAMPS.HAZARD_RED[3]);
  writeStrip(manifest, {
    id: 'ENM_EmberImp_Hurt', relPath: `${dir}/ENM_EmberImp_Hurt.png`, category: 'Enemy', biome: 'MagmaDepths',
    pivot: 'center', notes: 'Ember Imp damage flash (2f, 16x16)',
  }, [impHurt0, drawEmberImp(false, 1)]);
}
