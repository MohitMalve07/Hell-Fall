// @ts-check
// Batch 01: Player Character (24x32 px) — 8 animation sheets + 32x32 UI portrait.
// Art Bible §4: Small underground explorer with light-colored hair/helmet, distinctive red scarf (#EF5967),
// compact proportions, clearly visible weapon, dark boots, crisp 1px dark outline.

import { createSpriteBuf, writeStrip, writeAsset, INK, RAMPS } from '../lib/canvas.mjs';
import { PURE_WHITE, WARM_WHITE } from '../lib/palettes.mjs';

const P = {
  // Helmet (light, reads immediately against #101326 deep cavern)
  H0: RAMPS.PLAYER_HELM[0],
  H1: RAMPS.PLAYER_HELM[1],
  H2: RAMPS.PLAYER_HELM[2],
  H3: RAMPS.PLAYER_HELM[3],
  H4: RAMPS.PLAYER_HELM[4],
  // Headlamp glow
  L0: RAMPS.CYAN[3],
  L1: RAMPS.CYAN[4],
  // Light hair tuft
  A0: RAMPS.PLAYER_HAIR[1],
  A1: RAMPS.PLAYER_HAIR[2],
  A2: RAMPS.PLAYER_HAIR[3],
  // Skin
  S0: RAMPS.PLAYER_SKIN[0],
  S1: RAMPS.PLAYER_SKIN[1],
  S2: RAMPS.PLAYER_SKIN[2],
  S3: RAMPS.PLAYER_SKIN[3],
  // Iconic Red Scarf (#EF5967 anchor)
  R0: RAMPS.SCARF_RED[0],
  R1: RAMPS.SCARF_RED[1],
  R2: RAMPS.SCARF_RED[2],
  R3: RAMPS.SCARF_RED[3], // #EF5967
  R4: RAMPS.SCARF_RED[4],
  // Explorer suit/tunic
  T0: RAMPS.PLAYER_SUIT[0],
  T1: RAMPS.PLAYER_SUIT[1],
  T2: RAMPS.PLAYER_SUIT[2],
  T3: RAMPS.PLAYER_SUIT[3],
  // Dark boots
  B0: RAMPS.PLAYER_BOOT[0],
  B1: RAMPS.PLAYER_BOOT[1],
  B2: RAMPS.PLAYER_BOOT[2],
  B3: RAMPS.PLAYER_BOOT[3],
  // Weapon metal & gold/cyan accent
  M0: RAMPS.STEEL[0],
  M1: RAMPS.STEEL[1],
  M2: RAMPS.STEEL[2],
  M3: RAMPS.STEEL[3],
  M4: RAMPS.STEEL[4],
  G0: RAMPS.GOLD[2],
  G1: RAMPS.GOLD[3],
  G2: RAMPS.GOLD[4],
  C0: RAMPS.CYAN[2],
  C1: RAMPS.CYAN[3],
  C2: RAMPS.CYAN[4],
  F0: RAMPS.FIRE_ORANGE[2],
  F1: RAMPS.FIRE_ORANGE[3],
  F2: RAMPS.BLASTER_YEL[3],
  F3: PURE_WHITE,
  K:  INK,
};

/**
 * Shared modular explorer builder on a 24x32 Pixel-Core PixelBuf.
 * Keeps exact helmet, face, red scarf, torso, boots, and downward weapon consistent across ALL animations.
 */
function buildExplorer(opts = {}) {
  const {
    cx = 12,
    headY = 6,
    bodyY = 16,
    leanX = 0,
    squashY = 0,
    scarfMode = 'idle', // 'idle' | 'fall' | 'trail' | 'stomp' | 'land'
    scarfPhase = 0,
    legMode = 'stand',  // 'stand' | 'fall' | 'walk' | 'stomp' | 'land' | 'hurt'
    legPhase = 0,
    gunMode = 'down',   // 'down' | 'shoot' | 'stomp' | 'side' | 'hurt'
    gunRecoil = 0,
    muzzle = false,
    stompGlow = false,
    dust = false,
    hurtEyes = false,
  } = opts;

  const s = createSpriteBuf(24, 32);

  // ---- 1. Trailing scarf tail (drawn behind body) ----
  const sy = bodyY + squashY;
  const sx = cx + leanX;
  if (scarfMode === 'idle') {
    const sway = scarfPhase % 2;
    s.rect(sx - 6, sy + 1, 3, 2, P.R2);
    s.rect(sx - 8, sy + 2 + sway, 3, 2, P.R3);
    s.px(sx - 9, sy + 3 + sway, P.R1);
    s.px(sx - 7, sy + 1 + sway, P.R4);
  } else if (scarfMode === 'fall') {
    // Iconic billowing upward-left red scarf (two graceful layered ribbons, zero right-side arm confusion)
    const w = [0, 1, -1][scarfPhase % 3];
    // Primary long streamer billowing high up-left
    s.rect(sx - 5, sy - 2, 2, 3, P.R2);
    s.rect(sx - 7 + w, sy - 6, 3, 4, P.R3);
    s.rect(sx - 8 - w, sy - 10, 3, 4, P.R3);
    s.px(sx - 7 - w, sy - 11, P.R4);
    s.px(sx - 9 - w, sy - 9, P.R2);
    s.px(sx - 6 + w, sy - 5, P.R4);
    // Secondary shorter ribbon fluttering just below-left of primary
    s.rect(sx - 8, sy - 3 + w, 3, 2, P.R2);
    s.rect(sx - 10 + w, sy - 5, 3, 2, P.R3);
    s.px(sx - 10 + w, sy - 5, P.R4);
  } else if (scarfMode === 'trail') {
    const f = scarfPhase % 4;
    const wy = [0, -1, 0, 1][f];
    s.rect(sx - 6, sy, 3, 2, P.R2);
    s.rect(sx - 9, sy - 1 + wy, 4, 2, P.R3);
    s.rect(sx - 11, sy + wy, 3, 2, P.R2);
    s.px(sx - 8, sy - 1 + wy, P.R4);
    s.px(sx - 10, sy - 1 + wy, P.R3);
  } else if (scarfMode === 'stomp') {
    const f = scarfPhase % 2;
    // Dynamic twin crimson speed ribbons trailing straight up behind helmet
    s.rect(sx - 5, sy - 3, 2, 4, P.R2);
    s.rect(sx - 6 + f, sy - 8, 2, 5, P.R3);
    s.rect(sx - 7 + f, sy - 11, 2, 3, P.R4);
    s.rect(sx - 8 - f, sy - 6, 2, 3, P.R2);
    s.px(sx - 8 - f, sy - 7, P.R3);
  } else if (scarfMode === 'land') {
    const f = scarfPhase % 2;
    s.rect(sx - 7, sy + 1 - f, 4, 2, P.R3);
    s.rect(sx - 9, sy + 2 - f, 3, 2, P.R2);
    s.px(sx - 7, sy + 1 - f, P.R4);
  }

  // ---- 2. Backpack / Descent Pack (behind torso left) ----
  s.rect(sx - 5, sy + 1, 2, 5, P.T0);
  s.px(sx - 5, sy + 1, P.G1);
  s.px(sx - 5, sy + 4, P.C1);

  // ---- 3. Legs & Dark Boots ----
  const ly = sy + 6;
  if (legMode === 'stand') {
    // Left leg & boot
    s.rect(sx - 3, ly, 3, 3, P.T0);
    s.rect(sx - 4, ly + 2, 4, 3, P.B1);
    s.hline(sx - 4, sx - 1, ly + 4, P.B0);
    s.px(sx - 3, ly + 2, P.B3);
    // Right leg & boot
    s.rect(sx + 1, ly, 3, 3, P.T1);
    s.rect(sx + 1, ly + 2, 4, 3, P.B2);
    s.hline(sx + 1, sx + 4, ly + 4, P.B0);
    s.px(sx + 2, ly + 2, P.B3);
  } else if (legMode === 'fall') {
    const p = legPhase % 3;
    const lOff = [0, -1, 1][p];
    const rOff = [1, 0, -1][p];
    // Air-tucked agile legs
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
    // Boots slammed together downward for dive-stomp!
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

  // ---- 4. Compact Torso / Suit ----
  s.rect(sx - 3, sy + 1, 7, 5, P.T1);
  s.rect(sx - 3, sy + 1, 3, 5, P.T2);
  s.vline(sx + 3, sy + 1, sy + 5, P.T0);
  // Belt + gold clasp
  s.hline(sx - 3, sx + 3, sy + 5, P.B1);
  s.rect(sx - 1, sy + 5, 2, 1, P.G1);

  // ---- 5. Iconic Red Scarf Collar ----
  s.rect(sx - 4, sy - 1, 9, 3, P.R3);
  s.hline(sx - 3, sx + 2, sy - 1, P.R4);
  s.hline(sx - 4, sx + 4, sy + 1, P.R1);
  // Scarf knot / front bib
  s.rect(sx - 1, sy + 1, 3, 2, P.R3);
  s.px(sx, sy + 1, P.R4);
  s.px(sx + 1, sy + 2, P.R2);

  // ---- 6. Head, Face, Hair Tuft & Light Explorer Helmet ----
  const hx = cx + leanX;
  const hy = headY + squashY;
  // Face
  s.rect(hx - 3, hy + 4, 7, 4, P.S2);
  s.rect(hx - 3, hy + 4, 2, 4, P.S3);
  s.vline(hx + 3, hy + 4, hy + 7, P.S1);
  // Light hair tuft peeking on left/brow
  s.rect(hx - 4, hy + 4, 2, 3, P.A1);
  s.px(hx - 4, hy + 4, P.A2);
  s.px(hx + 3, hy + 4, P.A0);
  // Expressive eyes (readable at 1x)
  if (hurtEyes) {
    s.px(hx - 1, hy + 5, P.K); s.px(hx, hy + 6, P.K);
    s.px(hx + 2, hy + 5, P.K); s.px(hx + 1, hy + 6, P.K);
  } else {
    s.vline(hx - 1, hy + 5, hy + 6, P.K);
    s.vline(hx + 2, hy + 5, hy + 6, P.K);
    s.px(hx - 1, hy + 5, P.H4); // bright eye glint
    s.px(hx + 2, hy + 5, P.H4);
  }
  // Light Explorer Helmet (compact dome with bright top-left highlight & cyan headlamp)
  s.rect(hx - 4, hy + 1, 9, 3, P.H2);
  s.rect(hx - 3, hy, 7, 1, P.H3);
  s.rect(hx - 3, hy + 1, 4, 2, P.H3);
  s.rect(hx - 2, hy, 3, 2, P.H4);
  s.hline(hx - 4, hx + 4, hy + 3, P.H1); // helmet brim
  s.px(hx + 4, hy + 3, P.H0);
  // Glowing headlamp crystal on helmet center-front
  s.rect(hx, hy + 1, 2, 2, P.L0);
  s.px(hx, hy + 1, P.L1);

  // ---- 7. Clearly Visible Weapon (Downward Blaster!) ----
  if (gunMode === 'down' || gunMode === 'shoot') {
    const gx = sx + 4;
    const gy = sy + 2 - gunRecoil;
    // Near arm holding weapon
    s.rect(sx + 2, sy + 1, 2, 3, P.T2);
    s.px(sx + 3, sy + 3, P.S2); // gloved/hand grip
    // Downward blaster body
    s.rect(gx, gy, 3, 6, P.M2);
    s.vline(gx, gy, gy + 5, P.M3);
    s.vline(gx + 2, gy + 1, gy + 5, P.M1);
    s.hline(gx, gx + 2, gy, P.M4);
    // Glowing power core & muzzle tip
    s.px(gx + 1, gy + 2, P.C1);
    s.px(gx + 1, gy + 3, P.C2);
    s.rect(gx, gy + 6, 3, 2, P.G1);
    s.px(gx + 1, gy + 6, P.G2);
    if (muzzle) {
      // Bright yellow-white firing flash right at barrel mouth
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
    // Weapon holstered/tucked cleanly along right flank during stomp
    s.rect(sx + 3, sy + 1, 2, 5, P.M2);
    s.px(sx + 3, sy + 1, P.M4);
    s.px(sx + 4, sy + 3, P.C1);
  } else if (gunMode === 'hurt') {
    s.rect(sx + 4, sy, 3, 5, P.M2);
    s.px(sx + 5, sy + 1, P.C1);
  }

  // ---- 8. Crisp 1px Dark Outline via Pixel-Core propOutline ----
  s.outline(INK, { sides: 'all', corners: false });

  // ---- 9. Optional Action Energy Effects (outside outline) ----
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

export function generateCharacters(manifest) {
  const dir = 'Characters/Player';

  // 1. CHR_Player_Idle (2 frames, 48x32)
  writeStrip(manifest, {
    id: 'CHR_Player_Idle',
    relPath: `${dir}/CHR_Player_Idle.png`,
    category: 'Character',
    pivot: 'bottom_center',
    notes: 'Explorer idle breathing cycle (2f, 24x32 per frame)',
  }, [
    buildExplorer({ headY: 6, bodyY: 16, scarfMode: 'idle', scarfPhase: 0, legMode: 'stand', gunMode: 'down' }),
    buildExplorer({ headY: 7, bodyY: 17, scarfMode: 'idle', scarfPhase: 1, legMode: 'stand', gunMode: 'down' }),
  ]);

  // 2. CHR_Player_Fall (3 frames, 72x32) — core gameplay silhouette!
  writeStrip(manifest, {
    id: 'CHR_Player_Fall',
    relPath: `${dir}/CHR_Player_Fall.png`,
    category: 'Character',
    pivot: 'center',
    notes: 'Continuous downward fall with billowing upward red scarf (3f, 24x32 per frame)',
  }, [
    buildExplorer({ headY: 10, bodyY: 20, scarfMode: 'fall', scarfPhase: 0, legMode: 'fall', legPhase: 0, gunMode: 'down' }),
    buildExplorer({ headY: 10, bodyY: 20, scarfMode: 'fall', scarfPhase: 1, legMode: 'fall', legPhase: 1, gunMode: 'down' }),
    buildExplorer({ headY: 10, bodyY: 20, scarfMode: 'fall', scarfPhase: 2, legMode: 'fall', legPhase: 2, gunMode: 'down' }),
  ]);

  // 3. CHR_Player_Move (4 frames, 96x32)
  writeStrip(manifest, {
    id: 'CHR_Player_Move',
    relPath: `${dir}/CHR_Player_Move.png`,
    category: 'Character',
    pivot: 'bottom_center',
    notes: 'Horizontal movement / drift cycle facing right; flipX for left (4f, 24x32 per frame)',
  }, [
    buildExplorer({ headY: 6, bodyY: 16, leanX: 1, scarfMode: 'trail', scarfPhase: 0, legMode: 'walk', legPhase: 0, gunMode: 'side' }),
    buildExplorer({ headY: 7, bodyY: 17, leanX: 1, scarfMode: 'trail', scarfPhase: 1, legMode: 'walk', legPhase: 1, gunMode: 'side' }),
    buildExplorer({ headY: 6, bodyY: 16, leanX: 1, scarfMode: 'trail', scarfPhase: 2, legMode: 'walk', legPhase: 2, gunMode: 'side' }),
    buildExplorer({ headY: 7, bodyY: 17, leanX: 1, scarfMode: 'trail', scarfPhase: 3, legMode: 'walk', legPhase: 3, gunMode: 'side' }),
  ]);

  // 4. CHR_Player_Shoot (2 frames, 48x32)
  writeStrip(manifest, {
    id: 'CHR_Player_Shoot',
    relPath: `${dir}/CHR_Player_Shoot.png`,
    category: 'Character',
    pivot: 'center',
    notes: 'Automatic downward shooting recoil + muzzle glow (2f, 24x32 per frame)',
  }, [
    buildExplorer({ headY: 9, bodyY: 19, scarfMode: 'fall', scarfPhase: 0, legMode: 'fall', legPhase: 0, gunMode: 'shoot', gunRecoil: 1, muzzle: true }),
    buildExplorer({ headY: 10, bodyY: 20, scarfMode: 'fall', scarfPhase: 1, legMode: 'fall', legPhase: 1, gunMode: 'down', gunRecoil: 0, muzzle: false }),
  ]);

  // 5. CHR_Player_Stomp (2 frames, 48x32)
  writeStrip(manifest, {
    id: 'CHR_Player_Stomp',
    relPath: `${dir}/CHR_Player_Stomp.png`,
    category: 'Character',
    pivot: 'center',
    notes: 'Triggered boots-first dive stomp with cyan kinetic streaks (2f, 24x32 per frame)',
  }, [
    buildExplorer({ headY: 11, bodyY: 20, scarfMode: 'stomp', scarfPhase: 0, legMode: 'stomp', gunMode: 'stomp', stompGlow: true }),
    buildExplorer({ headY: 11, bodyY: 20, scarfMode: 'stomp', scarfPhase: 1, legMode: 'stomp', gunMode: 'stomp', stompGlow: true }),
  ]);

  // 6. CHR_Player_Damage (2 frames, 48x32)
  const dmg0 = buildExplorer({ headY: 7, bodyY: 17, leanX: -1, scarfMode: 'fall', scarfPhase: 1, legMode: 'hurt', gunMode: 'hurt', hurtEyes: true });
  dmg0.flash(PURE_WHITE, RAMPS.HAZARD_RED[3]);
  const dmg1 = buildExplorer({ headY: 7, bodyY: 17, leanX: -1, scarfMode: 'fall', scarfPhase: 2, legMode: 'hurt', gunMode: 'hurt', hurtEyes: true });
  writeStrip(manifest, {
    id: 'CHR_Player_Damage',
    relPath: `${dir}/CHR_Player_Damage.png`,
    category: 'Character',
    pivot: 'center',
    notes: 'Hit flash and recoil stagger (2f, 24x32 per frame)',
  }, [dmg0, dmg1]);

  // 7. CHR_Player_Death (4 frames, 96x32)
  const d0 = buildExplorer({ headY: 8, bodyY: 18, leanX: -2, scarfMode: 'fall', scarfPhase: 0, legMode: 'hurt', gunMode: 'hurt', hurtEyes: true });
  d0.flash(RAMPS.HAZARD_RED[4], RAMPS.HAZARD_RED[2]);

  const d1 = createSpriteBuf(24, 32);
  // Shattering explorer burst + knocked helmet + glowing core
  d1.disc(12, 16, 6, P.F1);
  d1.disc(12, 16, 4, P.F2);
  d1.disc(12, 16, 2, P.F3);
  d1.rect(7, 6, 7, 3, P.H3); // flying helmet
  d1.px(9, 7, P.L1);
  d1.rect(4, 15, 4, 2, P.R3); // scarf chunk
  d1.rect(16, 18, 3, 2, P.R3);
  d1.rect(8, 23, 3, 3, P.B2); // boot
  d1.rect(14, 22, 3, 3, P.B1);
  d1.outline(INK);

  const d2 = createSpriteBuf(24, 32);
  // Expanding ring of sparks, helmet spinning, scarf fluttering
  d2.rect(5, 4, 5, 3, P.H2);
  d2.px(6, 5, P.L0);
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
  // Final lingering scarf ribbon & fading cyan/red embers
  d3.rect(9, 14, 4, 2, P.R3);
  d3.rect(12, 15, 3, 1, P.R2);
  d3.px(10, 14, P.R4);
  d3.px(6, 9, P.F1);
  d3.px(18, 11, P.C1);
  d3.px(8, 22, P.R1);
  d3.px(16, 20, P.F0);
  d3.outline(INK);

  writeStrip(manifest, {
    id: 'CHR_Player_Death',
    relPath: `${dir}/CHR_Player_Death.png`,
    category: 'Character',
    pivot: 'center',
    notes: 'Multi-stage defeat dissolution with flying helmet and red scarf (4f, 24x32 per frame)',
  }, [d0, d1, d2, d3]);

  // 8. CHR_Player_Landing (2 frames, 48x32)
  writeStrip(manifest, {
    id: 'CHR_Player_Landing',
    relPath: `${dir}/CHR_Player_Landing.png`,
    category: 'Character',
    pivot: 'bottom_center',
    notes: 'Squash landing impact with dust puffs and recovery (2f, 24x32 per frame)',
  }, [
    buildExplorer({ headY: 9, bodyY: 18, squashY: 1, scarfMode: 'land', scarfPhase: 0, legMode: 'land', legPhase: 0, gunMode: 'down', dust: true }),
    buildExplorer({ headY: 7, bodyY: 17, squashY: 0, scarfMode: 'land', scarfPhase: 1, legMode: 'land', legPhase: 1, gunMode: 'down', dust: false }),
  ]);

  // 9. UI_Portrait_Player (32x32) — Main Menu character preview (Art Bible §10)
  const port = createSpriteBuf(32, 32);
  // Subtle dark-blue badge backing? Keep transparent outside character bust so it sits cleanly inside any UI frame!
  // Shoulders & jacket
  port.rect(7, 23, 18, 8, P.T1);
  port.rect(7, 23, 7, 8, P.T2);
  port.rect(20, 23, 5, 8, P.T0);
  // Flowing red scarf collar + trailing ribbon
  port.rect(6, 19, 20, 5, P.R3);
  port.hline(8, 23, 19, P.R4);
  port.hline(6, 25, 23, P.R1);
  port.rect(13, 23, 6, 5, P.R3);
  port.rect(14, 23, 2, 4, P.R4);
  port.rect(3, 21, 4, 5, P.R2);
  port.px(4, 21, P.R3);
  // Head & Face
  port.rect(9, 10, 14, 10, P.S2);
  port.rect(9, 10, 4, 10, P.S3);
  port.rect(20, 10, 3, 10, P.S1);
  // Light hair tufts
  port.rect(8, 11, 3, 6, P.A1);
  port.rect(8, 11, 2, 3, P.A2);
  port.rect(21, 11, 3, 5, P.A0);
  // Determined eyes
  port.rect(12, 13, 2, 3, P.K);
  port.px(12, 13, WARM_WHITE);
  port.rect(18, 13, 2, 3, P.K);
  port.px(18, 13, WARM_WHITE);
  // Light Explorer Helmet dome
  port.rect(7, 5, 18, 6, P.H2);
  port.rect(9, 3, 14, 3, P.H3);
  port.rect(11, 2, 10, 2, P.H3);
  port.rect(10, 4, 6, 4, P.H4);
  port.hline(7, 24, 10, P.H1);
  port.hline(7, 24, 11, P.H0);
  // Glowing Cyan Headlamp on helmet front
  port.rect(14, 5, 4, 4, P.M1);
  port.rect(15, 6, 2, 2, P.L0);
  port.px(15, 6, P.L1);
  port.outline(INK);

  writeAsset(manifest, {
    id: 'UI_Portrait_Player',
    relPath: 'UI/UI_Portrait_Player.png',
    category: 'UI',
    notes: 'Explorer close-up bust portrait for Main Menu character preview (32x32)',
  }, port.toImage());
}
