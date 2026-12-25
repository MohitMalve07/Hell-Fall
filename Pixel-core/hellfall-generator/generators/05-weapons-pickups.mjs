// @ts-check
// Batch 05: All 5 Weapons (Projectiles + HUD Icons) & All 6 Pickups + Active Shield Aura.
// Art Bible §2, §8, §13 + GDD §5, §10.

import { createSpriteBuf, writeAsset, writeStrip, INK, RAMPS } from '../lib/canvas.mjs';
import { PURE_WHITE } from '../lib/palettes.mjs';

function makeWeaponIconFrame(drawFn) {
  const s = createSpriteBuf(16, 16);
  drawFn(s);
  s.outline(INK);
  return s.toImage();
}

export function generateWeaponsAndPickups(manifest) {
  const wDir = 'Weapons';
  const pDir = 'Pickups';
  const ST = RAMPS.STEEL;
  const DM = RAMPS.DARK_METAL;
  const BY = RAMPS.BLASTER_YEL;
  const FO = RAMPS.FIRE_ORANGE;
  const HR = RAMPS.HAZARD_RED;
  const CY = RAMPS.CYAN;
  const GD = RAMPS.GOLD;

  // =========================================================================
  // WEAPONS & PROJECTILES (5 weapons from GDD §5 & Art Bible §8)
  // =========================================================================

  // 1. Basic Blaster — Small yellow projectile (4x6, 2f) + 16x16 icon
  const bb0 = createSpriteBuf(4, 6);
  bb0.rect(1, 0, 2, 6, BY[2]);
  bb0.rect(1, 1, 2, 4, BY[3]);
  bb0.vline(1, 2, 4, PURE_WHITE);
  bb0.px(0, 2, BY[1]); bb0.px(3, 2, BY[1]);
  const bb1 = createSpriteBuf(4, 6);
  bb1.rect(1, 0, 2, 6, BY[3]);
  bb1.vline(1, 1, 4, PURE_WHITE);
  bb1.px(2, 2, PURE_WHITE);
  bb1.px(0, 3, BY[2]); bb1.px(3, 3, BY[2]);
  writeStrip(manifest, {
    id: 'PROJ_BasicBlaster', relPath: `${wDir}/PROJ_BasicBlaster.png`, category: 'Weapon',
    notes: 'Basic Blaster small yellow downward projectile (2f, 4x6)',
  }, [bb0, bb1]);

  writeAsset(manifest, {
    id: 'WPN_Icon_BasicBlaster', relPath: `${wDir}/WPN_Icon_BasicBlaster.png`, category: 'Weapon',
    notes: 'Basic Blaster HUD & collection icon (16x16)',
  }, makeWeaponIconFrame((s) => {
    s.rect(3, 4, 10, 4, ST[2]);
    s.hline(3, 12, 4, ST[4]);
    s.rect(11, 5, 3, 2, BY[3]); s.px(13, 5, PURE_WHITE);
    s.rect(5, 8, 3, 5, DM[2]);
    s.px(6, 5, BY[3]); s.px(7, 5, BY[4]);
  }));

  // 2. Spread Gun — Vibrant orange projectiles (4x6, 2f) + 16x16 icon
  const sg0 = createSpriteBuf(4, 6);
  sg0.ellipse(2, 3, 1.8, 2.5, FO[2]);
  sg0.rect(1, 2, 2, 2, FO[4]);
  sg0.px(1, 2, PURE_WHITE);
  const sg1 = createSpriteBuf(4, 6);
  sg1.ellipse(2, 3, 1.9, 2.8, FO[3]);
  sg1.rect(1, 1, 2, 3, FO[4]);
  sg1.px(2, 2, PURE_WHITE);
  writeStrip(manifest, {
    id: 'PROJ_SpreadGun', relPath: `${wDir}/PROJ_SpreadGun.png`, category: 'Weapon',
    notes: 'Spread Gun orange projectile (spawn 3 in spread fan; 2f, 4x6)',
  }, [sg0, sg1]);

  writeAsset(manifest, {
    id: 'WPN_Icon_SpreadGun', relPath: `${wDir}/WPN_Icon_SpreadGun.png`, category: 'Weapon',
    notes: 'Spread Gun wide-muzzle HUD icon (16x16)',
  }, makeWeaponIconFrame((s) => {
    s.rect(2, 5, 8, 5, ST[2]);
    s.hline(2, 9, 5, ST[4]);
    // Flared triple-spread funnel muzzle
    s.rect(10, 3, 3, 9, FO[2]);
    s.vline(12, 4, 10, FO[4]);
    s.px(13, 3, FO[3]); s.px(13, 7, PURE_WHITE); s.px(13, 11, FO[3]);
    s.rect(3, 10, 3, 4, DM[2]);
  }));

  // 3. Burst Cannon — Larger red-orange heavy bullet (6x8, 2f) + 16x16 icon
  const bc0 = createSpriteBuf(6, 8);
  bc0.ellipse(3, 4, 2.5, 3.5, HR[2]);
  bc0.ellipse(3, 4.2, 1.8, 2.6, FO[3]);
  bc0.rect(2, 3, 2, 3, FO[4]);
  bc0.px(2, 4, PURE_WHITE);
  const bc1 = createSpriteBuf(6, 8);
  bc1.ellipse(3, 4, 2.7, 3.8, HR[3]);
  bc1.ellipse(3, 4.2, 2.0, 2.8, FO[4]);
  bc1.rect(2, 3, 2, 2, PURE_WHITE);
  writeStrip(manifest, {
    id: 'PROJ_BurstCannon', relPath: `${wDir}/PROJ_BurstCannon.png`, category: 'Weapon',
    notes: 'Burst Cannon larger red-orange heavy bullet (2f, 6x8)',
  }, [bc0, bc1]);

  writeAsset(manifest, {
    id: 'WPN_Icon_BurstCannon', relPath: `${wDir}/WPN_Icon_BurstCannon.png`, category: 'Weapon',
    notes: 'Burst Cannon twin-barrel heavy HUD icon (16x16)',
  }, makeWeaponIconFrame((s) => {
    s.rect(2, 3, 9, 7, DM[2]);
    s.hline(2, 10, 3, ST[3]);
    s.rect(11, 4, 3, 2, ST[3]); s.px(13, 4, FO[3]);
    s.rect(11, 7, 3, 2, ST[3]); s.px(13, 7, HR[3]);
    s.rect(4, 5, 4, 3, HR[3]); s.px(5, 5, FO[4]);
    s.rect(4, 10, 4, 4, DM[1]);
  }));

  // 4. Laser — Bright cyan continuous piercing beam (8x16, 2f vertically tileable, clean 1px transparent edge margins!)
  const lsFrames = [0, 1].map((f) => {
    const s = createSpriteBuf(8, 16);
    for (let y = 0; y < 16; y++) {
      const ripple = ((y + f * 8) % 8 === 0);
      // x=0 and x=7 remain transparent (alpha=0) to prevent spritesheet bleed in Unity
      s.px(1, y, CY[2], ripple ? 185 : 115);
      s.px(6, y, CY[2], ripple ? 185 : 115);
      s.px(2, y, CY[3]);
      s.px(5, y, CY[3]);
      s.px(3, y, ripple ? CY[4] : PURE_WHITE);
      s.px(4, y, ripple ? PURE_WHITE : CY[4]);
    }
    return s;
  });
  writeStrip(manifest, {
    id: 'PROJ_Laser', relPath: `${wDir}/PROJ_Laser.png`, category: 'Weapon',
    allowSoftAlpha: true, tileable: 'vertical',
    notes: 'Laser bright cyan continuous piercing vertical beam (2f, 8x16, seamless vertical tile)',
  }, lsFrames);

  const lImp = [0, 1, 2].map((f) => {
    const s = createSpriteBuf(12, 12);
    const r = 3.2 + f * 1.1;
    s.disc(6, 6, r, CY[2], 170);
    s.disc(6, 6, r * 0.65, CY[4]);
    s.disc(6, 6, Math.max(1, 2.2 - f * 0.4), PURE_WHITE);
    s.px(1 + f, 2, CY[4]); s.px(10 - f, 9, CY[4]);
    return s;
  });
  writeStrip(manifest, {
    id: 'PROJ_Laser_Impact', relPath: `${wDir}/PROJ_Laser_Impact.png`, category: 'Weapon',
    allowSoftAlpha: true,
    notes: 'Laser beam contact point flare (3f, 12x12)',
  }, lImp);

  writeAsset(manifest, {
    id: 'WPN_Icon_Laser', relPath: `${wDir}/WPN_Icon_Laser.png`, category: 'Weapon',
    notes: 'Laser Emitter HUD icon (16x16)',
  }, makeWeaponIconFrame((s) => {
    s.rect(2, 5, 7, 5, ST[2]);
    s.hline(2, 8, 5, ST[4]);
    s.rect(9, 4, 2, 7, CY[2]);
    s.rect(11, 6, 3, 3, CY[4]); s.px(13, 7, PURE_WHITE);
    s.rect(4, 6, 4, 2, CY[3]);
    s.rect(3, 10, 3, 4, DM[2]);
  }));

  // 5. Ricochet Gun — Bright bouncing energy orb (8x8, 2f) + 16x16 icon
  const ricFrames = [0, 1].map((f) => {
    const s = createSpriteBuf(8, 8);
    s.disc(4, 4, 3.2, CY[2]);
    s.disc(4, 4, 2.3, f ? CY[4] : GD[3]);
    s.disc(4, 4, 1.4, PURE_WHITE);
    // Crackling outer arc pixels rotating between frames
    if (f === 0) { s.px(1, 1, CY[4]); s.px(6, 6, CY[4]); }
    else { s.px(6, 1, CY[4]); s.px(1, 6, CY[4]); }
    return s;
  });
  writeStrip(manifest, {
    id: 'PROJ_RicochetOrb', relPath: `${wDir}/PROJ_RicochetOrb.png`, category: 'Weapon',
    notes: 'Ricochet Gun bright bouncing energy orb (2f, 8x8)',
  }, ricFrames);

  writeAsset(manifest, {
    id: 'WPN_Icon_RicochetGun', relPath: `${wDir}/WPN_Icon_RicochetGun.png`, category: 'Weapon',
    notes: 'Ricochet Gun orb-launcher HUD icon (16x16)',
  }, makeWeaponIconFrame((s) => {
    s.rect(2, 5, 7, 5, ST[2]);
    s.hline(2, 8, 5, ST[4]);
    s.disc(11, 7, 3.2, CY[2]);
    s.disc(11, 7, 2.0, CY[4]);
    s.px(10, 6, PURE_WHITE);
    s.rect(3, 10, 3, 4, DM[2]);
  }));

  // =========================================================================
  // PICKUPS & POWER-UPS (All 6 from GDD §10 + Active Shield Aura)
  // =========================================================================

  // 1. Coin (8x8, 4 frames spinning gold #FFC857 — Art Bible §2 & §13)
  const coinWidths = [3.0, 2.0, 1.0, 2.0];
  const coinFrames = coinWidths.map((rx, f) => {
    const s = createSpriteBuf(8, 8);
    s.ellipse(4, 4, rx, 3.2, GD[2]);
    if (rx >= 2.0) {
      s.ellipse(3.7, 3.7, rx - 0.8, 2.3, GD[3]);
      s.vline(4, 2, 5, f === 1 ? GD[4] : GD[1]);
      s.px(3, 2, GD[4]);
      if (f === 0) s.px(3, 2, PURE_WHITE);
    } else {
      s.vline(4, 1, 6, GD[4]);
      s.px(4, 2, PURE_WHITE);
    }
    s.outline(INK);
    return s;
  });
  writeStrip(manifest, {
    id: 'PKP_Coin', relPath: `${pDir}/PKP_Coin.png`, category: 'Pickup',
    notes: 'Spinning gold reward coin #FFC857 (4f, 8x8)',
  }, coinFrames);

  // 2. Health Pickup (12x12, 3f pulsing crimson heart)
  const hpFrames = [0, 1, 2].map((f) => {
    const s = createSpriteBuf(12, 12);
    const dy = f === 1 ? -1 : 0;
    const mat = [
      '..11..11..',
      '.13211221.',
      '134322221.',
      '133222211.',
      '122222211.',
      '.1222211..',
      '..12211...',
      '...111....',
      '....1.....',
    ];
    const hi = f === 2 ? PURE_WHITE : HR[4];
    s.matrix(mat, { '1': HR[1], '2': HR[2], '3': HR[3], '4': hi }, 1, 2 + dy);
    s.outline(INK);
    return s;
  });
  writeStrip(manifest, {
    id: 'PKP_Health', relPath: `${pDir}/PKP_Health.png`, category: 'Pickup',
    notes: 'Health restoration heart pickup (+1 HP; 3f, 12x12)',
  }, hpFrames);

  // 3. Temporary Damage Boost (12x12, 3f glowing crimson-orange power bolt)
  const dmgFrames = [0, 1, 2].map((f) => {
    const s = createSpriteBuf(12, 12);
    const dy = f === 1 ? -1 : 0;
    const mat = [
      '....33....',
      '...343....',
      '..3432....',
      '.3432222..',
      '.2333432..',
      '....2332..',
      '...2342...',
      '...232....',
      '..221.....',
    ];
    s.matrix(mat, { '1': HR[1], '2': HR[3], '3': FO[3], '4': f === 2 ? PURE_WHITE : FO[4] }, 1, 2 + dy);
    s.outline(INK);
    return s;
  });
  writeStrip(manifest, {
    id: 'PKP_DamageBoost', relPath: `${pDir}/PKP_DamageBoost.png`, category: 'Pickup',
    notes: 'Temporary damage boost lightning/power core (3f, 12x12)',
  }, dmgFrames);

  // 4. Fire-Rate Boost (12x12, 3f twin rapid-fire gold-cyan chevrons)
  const frFrames = [0, 1, 2].map((f) => {
    const s = createSpriteBuf(12, 12);
    const shift = f === 1 ? -1 : 0;
    const mat = [
      '...3443...',
      '..34..43..',
      '.32....23.',
      '...1221...',
      '..124421..',
      '.12....21.',
      '...1221...',
      '..12..21..',
    ];
    s.matrix(mat, { '1': CY[2], '2': CY[3], '3': GD[3], '4': f === 2 ? PURE_WHITE : GD[4] }, 1, 2 + shift);
    s.outline(INK);
    return s;
  });
  writeStrip(manifest, {
    id: 'PKP_FireRateBoost', relPath: `${pDir}/PKP_FireRateBoost.png`, category: 'Pickup',
    notes: 'Temporary fire-rate boost twin chevrons (3f, 12x12)',
  }, frFrames);

  // 5. Weapon Modification Pickup (12x12, 3f glowing cyan-gold upgrade module)
  const modFrames = [0, 1, 2].map((f) => {
    const s = createSpriteBuf(12, 12);
    const dy = f === 1 ? -1 : 0;
    s.rect(2, 2 + dy, 8, 8, ST[2]);
    s.hline(3, 8, 2 + dy, GD[3]);
    s.hline(3, 8, 9 + dy, GD[2]);
    s.vline(2, 3 + dy, 8 + dy, GD[3]);
    s.vline(9, 3 + dy, 8 + dy, GD[1]);
    // Glowing cyan + core inside crate
    s.rect(4, 4 + dy, 4, 4, CY[2]);
    s.hline(4, 7, 5 + dy, f === 2 ? PURE_WHITE : CY[4]);
    s.vline(5, 4 + dy, 7 + dy, f === 2 ? PURE_WHITE : CY[4]);
    s.outline(INK);
    return s;
  });
  writeStrip(manifest, {
    id: 'PKP_WeaponMod', relPath: `${pDir}/PKP_WeaponMod.png`, category: 'Pickup',
    notes: 'In-run weapon modification upgrade chip (3f, 12x12)',
  }, modFrames);

  // 6. Protective Shield Pickup (12x12, 3f cyan energy shield crest)
  const shFrames = [0, 1, 2].map((f) => {
    const s = createSpriteBuf(12, 12);
    const dy = f === 1 ? -1 : 0;
    const mat = [
      '.23344332.',
      '2344333221',
      '2343322211',
      '2333222111',
      '2332222111',
      '.23222111.',
      '..222111..',
      '...2111...',
      '....11....',
    ];
    s.matrix(mat, { '1': CY[1], '2': CY[2], '3': CY[3], '4': f === 2 ? PURE_WHITE : CY[4] }, 1, 2 + dy);
    s.outline(INK);
    return s;
  });
  writeStrip(manifest, {
    id: 'PKP_Shield', relPath: `${pDir}/PKP_Shield.png`, category: 'Pickup',
    notes: 'Protective shield pickup crest (3f, 12x12)',
  }, shFrames);

  // 7. Active Protective Shield Bubble Aura around Player (32x36, 3f translucent energy barrier)
  const auraFrames = [0, 1, 2].map((f) => {
    const s = createSpriteBuf(32, 36);
    const cx = 16, cy = 18, rx = 14, ry = 16;
    for (let y = 0; y < 36; y++) {
      for (let x = 0; x < 32; x++) {
        const nx = (x + 0.5 - cx) / rx;
        const ny = (y + 0.5 - cy) / ry;
        const d = Math.hypot(nx, ny);
        if (d > 1.0) continue;
        if (d > 0.89) s.px(x, y, CY[4], 230);
        else if (d > 0.78) s.px(x, y, CY[3], 130);
        else if (((x + y + f * 4) % 10 === 0) && d > 0.45) s.px(x, y, CY[4], 90);
        else s.px(x, y, CY[2], 36);
      }
    }
    // Rotating specular glint arc on upper-left rim
    const gx = 7 + f, gy = 6 + f;
    s.px(gx, gy, PURE_WHITE, 255);
    s.px(gx + 1, gy - 1, PURE_WHITE, 230);
    s.px(gx - 1, gy + 1, CY[4], 220);
    return s;
  });
  writeStrip(manifest, {
    id: 'VFX_PlayerShield', relPath: 'VFX/VFX_PlayerShield.png', category: 'VFX',
    allowSoftAlpha: true,
    notes: 'Active protective cyan energy shield bubble worn around player (3f, 32x36)',
  }, auraFrames);
}
