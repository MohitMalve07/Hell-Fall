// @ts-check
// Batch 06: All 9 Visual Effects (Art Bible §9, §13 — short 3-8 frame vibrant retro pixel VFX).
// Muzzle flash, Projectile impact, Enemy death, Stomp impact, Coin collection,
// Player damage flash, Player death explosion, Power-up activation, Environmental particles atlas.

import { createSpriteBuf, writeStrip, RAMPS } from '../lib/canvas.mjs';
import { PURE_WHITE } from '../lib/palettes.mjs';

export function generateVFX(manifest) {
  const dir = 'VFX';
  const BY = RAMPS.BLASTER_YEL;
  const FO = RAMPS.FIRE_ORANGE;
  const HR = RAMPS.HAZARD_RED;
  const CY = RAMPS.CYAN;
  const GD = RAMPS.GOLD;
  const SP = RAMPS.SLIME_PURP;
  const AC = RAMPS.ACID_GREEN;

  // 1. VFX_MuzzleFlash (12x12, 3 frames)
  const muz = [0, 1, 2].map((f) => {
    const s = createSpriteBuf(12, 12);
    if (f === 0) {
      s.disc(6, 4, 3.8, FO[3]);
      s.disc(6, 3.5, 2.5, BY[3]);
      s.disc(6, 3, 1.5, PURE_WHITE);
      s.vline(6, 5, 10, BY[3]);
      s.hline(2, 10, 4, FO[2]);
    } else if (f === 1) {
      s.disc(6, 5, 3.0, FO[2]);
      s.disc(6, 4.5, 1.8, BY[4]);
      s.px(2, 3, FO[3]); s.px(9, 3, FO[3]);
      s.px(4, 9, BY[3]); s.px(8, 9, BY[3]);
    } else {
      s.px(3, 5, FO[2]); s.px(8, 6, FO[2]); s.px(6, 9, BY[3]);
      s.px(6, 4, FO[3]);
    }
    return s;
  });
  writeStrip(manifest, {
    id: 'VFX_MuzzleFlash', relPath: `${dir}/VFX_MuzzleFlash.png`, category: 'VFX',
    pivot: 'top_center', notes: 'Weapon downward muzzle flash (3f, 12x12)',
  }, muz);

  // 2. VFX_Projectile_Impact (16x16, 4 frames)
  const imp = [0, 1, 2, 3].map((f) => {
    const s = createSpriteBuf(16, 16);
    if (f === 0) {
      s.disc(8, 8, 4.2, FO[3]);
      s.disc(8, 8, 2.6, BY[4]);
      s.disc(8, 8, 1.4, PURE_WHITE);
    } else if (f === 1) {
      // Expanding spark ring + diagonal rays
      for (let i = 0; i < 8; i++) {
        const a = (i * Math.PI) / 4;
        s.rect(Math.round(8 + Math.cos(a) * 4.5 - 0.5), Math.round(8 + Math.sin(a) * 4.5 - 0.5), 2, 2, i % 2 ? BY[3] : FO[3]);
      }
      s.disc(8, 8, 2.4, PURE_WHITE);
    } else if (f === 2) {
      for (let i = 0; i < 8; i++) {
        const a = (i * Math.PI) / 4 + 0.2;
        s.px(Math.round(8 + Math.cos(a) * 6.0), Math.round(8 + Math.sin(a) * 6.0), i % 2 ? BY[3] : FO[2]);
        s.px(Math.round(8 + Math.cos(a) * 3.8), Math.round(8 + Math.sin(a) * 3.8), FO[3]);
      }
    } else {
      for (let i = 0; i < 6; i++) {
        const a = (i * Math.PI) / 3;
        s.px(Math.round(8 + Math.cos(a) * 6.8), Math.round(8 + Math.sin(a) * 6.8), FO[1]);
      }
    }
    return s;
  });
  writeStrip(manifest, {
    id: 'VFX_Projectile_Impact', relPath: `${dir}/VFX_Projectile_Impact.png`, category: 'VFX',
    notes: 'Projectile hit spark pop (4f, 16x16)',
  }, imp);

  // 3. VFX_Enemy_Death (24x24, 6 frames — punchy purple/cyan/white pop)
  const ed = [0, 1, 2, 3, 4, 5].map((f) => {
    const s = createSpriteBuf(24, 24);
    const cx = 12, cy = 12;
    if (f === 0) {
      s.disc(cx, cy, 6.2, SP[3]);
      s.disc(cx, cy, 4.2, CY[4]);
      s.disc(cx, cy, 2.5, PURE_WHITE);
    } else if (f === 1) {
      s.disc(cx, cy, 8.2, SP[2]);
      s.disc(cx, cy, 6.0, SP[4]);
      s.disc(cx, cy, 3.2, PURE_WHITE);
    } else if (f === 2) {
      // Hollowing shock ring + flying puffs
      for (let y = 1; y < 23; y++) for (let x = 1; x < 23; x++) {
        const d = Math.hypot(x - cx, y - cy);
        if (d <= 9.2 && d >= 5.0) s.px(x, y, d < 6.8 ? CY[4] : SP[3]);
      }
      for (let i = 0; i < 6; i++) {
        const a = (i * Math.PI) / 3;
        s.disc(cx + Math.cos(a) * 7.5, cy + Math.sin(a) * 7.5, 2.0, SP[4]);
      }
    } else if (f === 3) {
      for (let i = 0; i < 8; i++) {
        const a = (i * Math.PI) / 4;
        const r = i % 2 ? 8.5 : 6.8;
        s.disc(cx + Math.cos(a) * r, cy + Math.sin(a) * r, i % 2 ? 1.8 : 1.3, i % 2 ? SP[3] : CY[3]);
      }
    } else if (f === 4) {
      for (let i = 0; i < 8; i++) {
        const a = (i * Math.PI) / 4 + 0.15;
        s.rect(Math.round(cx + Math.cos(a) * 9.5), Math.round(cy + Math.sin(a) * 9.5), 2, 2, i % 2 ? SP[2] : CY[2]);
      }
    } else {
      for (let i = 0; i < 6; i++) {
        const a = (i * Math.PI) / 3 + 0.3;
        s.px(Math.round(cx + Math.cos(a) * 10.5), Math.round(cy + Math.sin(a) * 10.5), i % 2 ? SP[1] : CY[2]);
      }
    }
    return s;
  });
  writeStrip(manifest, {
    id: 'VFX_Enemy_Death', relPath: `${dir}/VFX_Enemy_Death.png`, category: 'VFX',
    notes: 'Enemy defeat pixel explosion & smoke puffs (6f, 24x24)',
  }, ed);

  // 4. VFX_Stomp_Impact (32x16, 5 frames — crisp horizontal shockwave slam!)
  const stomp = [0, 1, 2, 3, 4].map((f) => {
    const s = createSpriteBuf(32, 16);
    const cy = 11;
    if (f === 0) {
      s.ellipse(16, cy, 7, 3.5, CY[3]);
      s.ellipse(16, cy, 4.5, 2.2, PURE_WHITE);
      s.vline(16, 2, 9, CY[4]);
    } else if (f === 1) {
      s.ellipse(16, cy, 12, 4.2, CY[2]);
      s.ellipse(16, cy, 10, 3.0, CY[4]);
      s.ellipse(16, cy, 6, 1.8, PURE_WHITE);
      // Upward kinetic dust shards
      s.rect(6, 5, 2, 3, CY[3]); s.rect(24, 5, 2, 3, CY[3]);
    } else if (f === 2) {
      // Wide crisp ring split outward
      for (let x = 2; x < 30; x++) {
        const dx = Math.abs(x - 16);
        if (dx >= 7 && dx <= 14) {
          s.px(x, cy - 1, CY[4]);
          s.px(x, cy, PURE_WHITE);
          s.px(x, cy + 1, CY[2]);
        }
      }
      s.rect(4, 3, 2, 2, GD[3]); s.rect(26, 3, 2, 2, GD[3]);
    } else if (f === 3) {
      s.rect(1, cy - 2, 5, 3, CY[3]); s.px(2, cy - 1, CY[4]);
      s.rect(26, cy - 2, 5, 3, CY[3]); s.px(29, cy - 1, CY[4]);
      s.px(5, 4, CY[2]); s.px(26, 4, CY[2]);
    } else {
      s.rect(0, cy - 1, 3, 2, CY[1]);
      s.rect(29, cy - 1, 3, 2, CY[1]);
      s.px(3, 6, CY[1]); s.px(28, 6, CY[1]);
    }
    return s;
  });
  writeStrip(manifest, {
    id: 'VFX_Stomp_Impact', relPath: `${dir}/VFX_Stomp_Impact.png`, category: 'VFX',
    pivot: 'bottom_center', notes: 'Stomp landing shockwave burst (5f, 32x16)',
  }, stomp);

  // 5. VFX_Coin_Collect (16x16, 4 frames — bright gold 4-point arcade sparkle)
  const coinFx = [0, 1, 2, 3].map((f) => {
    const s = createSpriteBuf(16, 16);
    const r = [3, 6, 5, 2][f];
    if (f <= 2) {
      s.hline(8 - r, 8 + r, 8, GD[3]);
      s.vline(8, 8 - r, 8 + r, GD[3]);
      if (f <= 1) {
        s.hline(8 - Math.floor(r * 0.6), 8 + Math.floor(r * 0.6), 8, PURE_WHITE);
        s.vline(8, 8 - Math.floor(r * 0.6), 8 + Math.floor(r * 0.6), PURE_WHITE);
      }
      if (f >= 1) {
        // Diagonal golden glints
        const d = f === 1 ? 3 : 5;
        s.px(8 - d, 8 - d, GD[4]); s.px(8 + d, 8 - d, GD[4]);
        s.px(8 - d, 8 + d, GD[4]); s.px(8 + d, 8 + d, GD[4]);
      }
    } else {
      s.px(3, 3, GD[3]); s.px(12, 3, GD[3]); s.px(3, 12, GD[3]); s.px(12, 12, GD[3]);
    }
    return s;
  });
  writeStrip(manifest, {
    id: 'VFX_Coin_Collect', relPath: `${dir}/VFX_Coin_Collect.png`, category: 'VFX',
    notes: 'Golden sparkle burst on coin pickup (4f, 16x16)',
  }, coinFx);

  // 6. VFX_Player_Damage (24x32, 3 frames — sharp crimson hit flash & slash ring)
  const pdmg = [0, 1, 2].map((f) => {
    const s = createSpriteBuf(24, 32);
    const cx = 12, cy = 16;
    if (f === 0) {
      s.ellipse(cx, cy, 9, 12, HR[3], 170);
      for (let i = -7; i <= 7; i++) {
        s.px(cx + i, cy + i, PURE_WHITE);
        s.px(cx + i + 1, cy + i, HR[4]);
      }
    } else if (f === 1) {
      for (let y = 2; y < 30; y++) for (let x = 1; x < 23; x++) {
        const d = Math.hypot((x - cx) / 10, (y - cy) / 13);
        if (d <= 1.0 && d >= 0.78) s.px(x, y, HR[3], 220);
      }
      s.px(4, 6, PURE_WHITE); s.px(19, 25, PURE_WHITE);
    } else {
      for (let i = 0; i < 6; i++) {
        const a = (i * Math.PI) / 3;
        s.rect(Math.round(cx + Math.cos(a) * 9), Math.round(cy + Math.sin(a) * 12), 2, 2, HR[2], 180);
      }
    }
    return s;
  });
  writeStrip(manifest, {
    id: 'VFX_Player_Damage', relPath: `${dir}/VFX_Player_Damage.png`, category: 'VFX',
    allowSoftAlpha: true, notes: 'Player hit flash & crimson impact ring overlay (3f, 24x32)',
  }, pdmg);

  // 7. VFX_Player_Death (32x32, 8 frames — major event dramatic explosion per Art Bible §9!)
  const pdeath = [0, 1, 2, 3, 4, 5, 6, 7].map((f) => {
    const s = createSpriteBuf(32, 32);
    const cx = 16, cy = 16;
    if (f === 0) {
      s.disc(cx, cy, 5, PURE_WHITE);
      s.disc(cx, cy, 7, HR[4], 190);
    } else if (f === 1) {
      s.disc(cx, cy, 10, HR[3]);
      s.disc(cx, cy, 7, FO[3]);
      s.disc(cx, cy, 4, PURE_WHITE);
    } else if (f === 2) {
      s.disc(cx, cy, 13, FO[2]);
      s.disc(cx, cy, 10, FO[3]);
      s.disc(cx, cy, 6, BY[4]);
      s.disc(cx, cy, 3, PURE_WHITE);
    } else if (f === 3) {
      for (let y = 1; y < 31; y++) for (let x = 1; x < 31; x++) {
        const d = Math.hypot(x - cx, y - cy);
        if (d <= 14 && d >= 6) s.px(x, y, d < 8.5 ? BY[4] : d < 11.5 ? FO[3] : HR[2]);
      }
      for (let i = 0; i < 8; i++) {
        const a = (i * Math.PI) / 4;
        s.disc(cx + Math.cos(a) * 10, cy + Math.sin(a) * 10, 2.5, FO[4]);
      }
    } else if (f === 4) {
      for (let i = 0; i < 10; i++) {
        const a = (i * Math.PI) / 5;
        s.disc(cx + Math.cos(a) * 11.5, cy + Math.sin(a) * 11.5, 2.6, i % 2 ? HR[3] : FO[2]);
        s.px(Math.round(cx + Math.cos(a) * 13.5), Math.round(cy + Math.sin(a) * 13.5), BY[3]);
      }
    } else if (f === 5) {
      for (let i = 0; i < 8; i++) {
        const a = (i * Math.PI) / 4 + 0.2;
        s.disc(cx + Math.cos(a) * 12.5, cy + Math.sin(a) * 12.5, 2.0, i % 2 ? HR[2] : RAMPS.STEEL[1]);
      }
    } else if (f === 6) {
      for (let i = 0; i < 8; i++) {
        const a = (i * Math.PI) / 4 + 0.35;
        s.rect(Math.round(cx + Math.cos(a) * 13), Math.round(cy + Math.sin(a) * 13), 2, 2, i % 2 ? HR[1] : RAMPS.STEEL[1]);
      }
    } else {
      for (let i = 0; i < 6; i++) {
        const a = (i * Math.PI) / 3 + 0.5;
        s.px(Math.round(cx + Math.cos(a) * 14), Math.round(cy + Math.sin(a) * 14), HR[1]);
      }
    }
    return s;
  });
  writeStrip(manifest, {
    id: 'VFX_Player_Death', relPath: `${dir}/VFX_Player_Death.png`, category: 'VFX',
    allowSoftAlpha: true, notes: 'Major player death multi-stage explosion (8f, 32x32)',
  }, pdeath);

  // 8. VFX_Powerup_Activate (32x32, 6 frames — ascending cyan/gold aura ring)
  const pwr = [0, 1, 2, 3, 4, 5].map((f) => {
    const s = createSpriteBuf(32, 32);
    const ry = 26 - f * 4;
    const rad = 5 + f * 1.6;
    if (f <= 4) {
      for (let x = 2; x < 30; x++) {
        const dx = (x - 16) / rad;
        if (Math.abs(dx) <= 1) {
          const dy = Math.round(Math.sqrt(1 - dx * dx) * 3);
          s.px(x, ry + dy, CY[3]);
          s.px(x, ry + dy - 1, f % 2 ? GD[4] : PURE_WHITE);
          s.px(x, ry - dy, CY[2], 180);
        }
      }
    }
    // Rising sparkle pillars
    for (let i = 0; i < 4; i++) {
      const sx = 8 + i * 5;
      const sy = Math.max(2, 24 - f * 4 - (i % 2) * 3);
      s.vline(sx, sy, Math.min(28, sy + 3 - Math.floor(f / 2)), i % 2 ? GD[3] : CY[4]);
      s.px(sx, sy, PURE_WHITE);
    }
    return s;
  });
  writeStrip(manifest, {
    id: 'VFX_Powerup_Activate', relPath: `${dir}/VFX_Powerup_Activate.png`, category: 'VFX',
    allowSoftAlpha: true, notes: 'Ascending cyan-gold power-up activation ring (6f, 32x32)',
  }, pwr);

  // 9. VFX_Env_Particles (8x8 x 8 frames — complete environmental particle atlas!)
  // [0] Cavern dust mote, [1] Glowing cyan spore, [2] Magma rising ember, [3] Frozen snowflake,
  // [4] Metallic spark, [5] Falling rock chip, [6] Acid droplet, [7] Ancient Ruins gold rune glint
  const parts = [];
  // 0: dust mote
  { const s = createSpriteBuf(8, 8); s.rect(3, 3, 2, 2, RAMPS.UI_LAVENDER[3], 180); s.px(3, 3, PURE_WHITE, 220); parts.push(s); }
  // 1: glowing cyan spore
  { const s = createSpriteBuf(8, 8); s.disc(4, 4, 2.2, CY[2], 140); s.rect(3, 3, 2, 2, CY[4]); s.px(3, 3, PURE_WHITE); parts.push(s); }
  // 2: magma ember
  { const s = createSpriteBuf(8, 8); s.rect(3, 2, 2, 4, FO[2]); s.rect(3, 3, 2, 2, FO[4]); s.px(3, 4, PURE_WHITE); parts.push(s); }
  // 3: snowflake
  { const s = createSpriteBuf(8, 8); s.hline(2, 6, 4, CY[4]); s.vline(4, 2, 6, CY[4]); s.px(3, 3, PURE_WHITE); s.px(5, 5, PURE_WHITE); s.px(5, 3, PURE_WHITE); s.px(3, 5, PURE_WHITE); s.px(4, 4, PURE_WHITE); parts.push(s); }
  // 4: metal spark
  { const s = createSpriteBuf(8, 8); s.hline(1, 6, 4, BY[3]); s.rect(3, 3, 2, 2, PURE_WHITE); parts.push(s); }
  // 5: rock chip
  { const s = createSpriteBuf(8, 8); s.rect(2, 2, 4, 4, RAMPS.STEEL[2]); s.px(2, 2, RAMPS.STEEL[4]); s.px(5, 5, RAMPS.STEEL[0]); parts.push(s); }
  // 6: acid droplet
  { const s = createSpriteBuf(8, 8); s.px(4, 1, AC[3]); s.rect(3, 2, 2, 2, AC[3]); s.rect(2, 4, 4, 3, AC[2]); s.px(3, 4, AC[4]); parts.push(s); }
  // 7: gold rune glint
  { const s = createSpriteBuf(8, 8); s.hline(2, 6, 4, GD[3]); s.vline(4, 2, 6, GD[3]); s.px(4, 4, PURE_WHITE); parts.push(s); }

  writeStrip(manifest, {
    id: 'VFX_Env_Particles', relPath: `${dir}/VFX_Env_Particles.png`, category: 'VFX',
    allowSoftAlpha: true,
    notes: '8-sprite environmental particle atlas: dust, spore, ember, snowflake, spark, rock chip, acid drop, rune glint (8f, 8x8)',
  }, parts);
}
