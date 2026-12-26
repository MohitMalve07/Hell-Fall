// @ts-check
// Batch 04: All 7 Environmental Hazards + Falling Ice (GDD §7, §8 + Art Bible §7, §13).
// Spikes (Up/Down/Side), Lasers (Emitter + Beam), Falling Rocks & Falling Ice,
// Moving Platforms, Crumbling Platforms, Acid Pools, Crushing Walls.

import { createSpriteBuf, writeAsset, writeStrip, INK, RAMPS } from '../lib/canvas.mjs';
import { BIOMES, PURE_WHITE } from '../lib/palettes.mjs';

function drawSpikes(dir) {
  const s = createSpriteBuf(16, 16);
  const ST = RAMPS.STEEL;
  const HR = RAMPS.HAZARD_RED;
  const DM = RAMPS.DARK_METAL;

  // Author upright spikes first, then rotate if needed
  const base = createSpriteBuf(16, 16);
  // 3 razor-sharp metallic spikes cleanly inset from x=0 & x=15 so adjacent spike tiles wrap with 0 seam!
  for (const [cx, topY] of [[3, 4], [8, 2], [12, 4]]) {
    for (let y = topY; y <= 12; y++) {
      const t = (y - topY) / (12 - topY);
      const hw = Math.round(t * 1.45);
      for (let x = cx - hw; x <= cx + hw; x++) {
        let col = x < cx ? ST[3] : x === cx ? ST[2] : ST[1];
        if (y <= topY + 2) col = ST[4];
        if (y === topY) col = PURE_WHITE;
        if (y === 11 && x === cx) col = HR[3]; // crimson danger base cue
        base.px(x, y, col);
      }
    }
  }
  base.outline(INK);
  // Seamless edge-to-edge dark iron base plate (rows 13..15) so spikes tile cleanly without seam lines!
  base.rect(0, 13, 16, 3, DM[1]);
  base.hline(0, 15, 13, DM[3]);
  base.hline(0, 15, 15, DM[0]);

  const src = base.toImage();
  for (let y = 0; y < 16; y++) {
    for (let x = 0; x < 16; x++) {
      const k = (y * 16 + x) * 4;
      if (src.data[k + 3] === 0) continue;
      const col = (src.data[k] << 16) | (src.data[k + 1] << 8) | src.data[k + 2];
      if (dir === 'up') s.px(x, y, col);
      else if (dir === 'down') s.px(x, 15 - y, col);
      else if (dir === 'side') s.px(15 - y, x, col); // pointing right from left wall
    }
  }
  return s.toImage();
}

export function generateHazards(manifest) {
  const dir = 'Hazards';
  const ST = RAMPS.STEEL;
  const DM = RAMPS.DARK_METAL;
  const HR = RAMPS.HAZARD_RED;
  const CY = RAMPS.CYAN;
  const AC = RAMPS.ACID_GREEN;

  // 1. Spikes (Up, Down, Side — 16x16 each)
  writeAsset(manifest, {
    id: 'HAZ_Spikes_Up', relPath: `${dir}/HAZ_Spikes_Up.png`, category: 'Hazard',
    pivot: 'bottom_center', tileable: 'horizontal',
    notes: 'Upward floor spikes with bright metallic tips and red danger cue (16x16)',
  }, drawSpikes('up'));

  writeAsset(manifest, {
    id: 'HAZ_Spikes_Down', relPath: `${dir}/HAZ_Spikes_Down.png`, category: 'Hazard',
    pivot: 'top_center', tileable: 'horizontal',
    notes: 'Downward ceiling spikes (16x16)',
  }, drawSpikes('down'));

  writeAsset(manifest, {
    id: 'HAZ_Spikes_Side', relPath: `${dir}/HAZ_Spikes_Side.png`, category: 'Hazard',
    pivot: 'center', tileable: 'vertical',
    notes: 'Wall-mounted horizontal spikes facing right; flipX for left (16x16)',
  }, drawSpikes('side'));

  // 2. Laser Emitter (16x16, 3 frames: idle, charging warning, firing)
  const emitFrames = [0, 1, 2].map((f) => {
    const s = createSpriteBuf(16, 16);
    // Heavy wall-mounted metallic housing
    s.rect(0, 2, 11, 12, DM[2]);
    s.hline(0, 10, 2, ST[3]);
    s.hline(0, 10, 13, DM[0]);
    s.rect(2, 4, 6, 8, DM[1]);
    // Warning indicator LED strip
    const led = f === 0 ? DM[3] : f === 1 ? RAMPS.GOLD[3] : HR[3];
    s.rect(3, 6, 3, 4, led);
    if (f >= 1) s.px(4, 7, PURE_WHITE);
    // Emitter nozzle
    s.rect(11, 4, 3, 8, ST[2]);
    s.hline(11, 13, 4, ST[4]);
    // Glowing lens aperture
    if (f === 0) {
      s.rect(14, 6, 2, 4, HR[0]);
    } else if (f === 1) {
      s.rect(13, 5, 3, 6, HR[2]);
      s.rect(14, 6, 2, 4, HR[4]);
    } else {
      s.rect(13, 4, 3, 8, HR[3]);
      s.rect(14, 5, 2, 6, HR[4]);
      s.rect(14, 6, 2, 4, PURE_WHITE);
    }
    s.outline(INK);
    return s;
  });
  writeStrip(manifest, {
    id: 'HAZ_Laser_Emitter', relPath: `${dir}/HAZ_Laser_Emitter.png`, category: 'Hazard',
    notes: 'Periodic laser emitter (3f: idle, charge telegraph, active firing; 16x16)',
  }, emitFrames);

  // 3. Laser Beam (16x16 x 3f, tileable horizontal: telegraph line, full beam, pulsing flare)
  const beamFrames = [0, 1, 2].map((f) => {
    const s = createSpriteBuf(16, 16);
    if (f === 0) {
      // Symmetrical dashed crimson warning telegraph beam (x=0 and x=15 both gap -> 100% seamless tile!)
      for (let x = 0; x < 16; x++) {
        const dash = (x % 4 === 1 || x % 4 === 2);
        s.px(x, 7, HR[3], dash ? 210 : 60);
        s.px(x, 8, HR[4], dash ? 240 : 60);
      }
    } else {
      const flare = f === 2 ? 1 : 0;
      for (let x = 0; x < 16; x++) {
        const pulse = ((x + f * 5) % 8 === 0) ? 1 : 0;
        // Soft red outer glow band
        s.px(x, 3 - flare, HR[2], 110);
        s.px(x, 12 + flare, HR[2], 110);
        s.px(x, 4 - flare, HR[3], 200);
        s.px(x, 11 + flare, HR[3], 200);
        // Solid bright beam body
        for (let y = 5 - flare; y <= 10 + flare; y++) s.px(x, y, HR[3]);
        for (let y = 6; y <= 9; y++) s.px(x, y, HR[4]);
        // White-hot core
        s.px(x, 7, PURE_WHITE);
        s.px(x, 8, pulse ? HR[4] : PURE_WHITE);
      }
    }
    return s;
  });
  writeStrip(manifest, {
    id: 'HAZ_Laser_Beam', relPath: `${dir}/HAZ_Laser_Beam.png`, category: 'Hazard',
    allowSoftAlpha: true, tileable: 'horizontal',
    notes: 'Tileable glowing red laser beam (3f: telegraph, active beam, pulsing flare; 16x16)',
  }, beamFrames);

  // 4. Falling Rock (24x24, 3f: cracking warning, falling tumble A, falling tumble B)
  const rockFrames = [0, 1, 2].map((f) => {
    const s = createSpriteBuf(24, 24);
    const st = BIOMES.ForgottenCaverns.stone;
    const ang = f * 0.55;
    const cx = 12, cy = 12;
    // Irregular faceted boulder polygon rotated across frames
    const pts = [];
    const radii = [9.2, 8.0, 9.5, 7.6, 8.8, 9.4, 7.8, 8.6];
    for (let i = 0; i < 8; i++) {
      const a = ang + (i * Math.PI * 2) / 8;
      pts.push([cx + Math.cos(a) * radii[i], cy + Math.sin(a) * radii[i]]);
    }
    s.pb.poly(pts, st[2]);
    // Top-left lit facet + bottom-right shadow facet
    for (let y = 2; y < 22; y++) {
      for (let x = 2; x < 22; x++) {
        if (!s.pb.has(x, y)) continue;
        const dx = x - cx, dy = y - cy;
        if (dx + dy < -5) s.px(x, y, st[4]);
        else if (dx + dy < -1) s.px(x, y, st[3]);
        else if (dx + dy > 5) s.px(x, y, st[0]);
        else if (dx + dy > 2) s.px(x, y, st[1]);
      }
    }
    // High-contrast warning crack + bright rim glint (Art Bible §7)
    s.px(cx - 2, cy - 2, HR[3]); s.px(cx - 1, cy - 1, HR[3]); s.px(cx, cy, HR[4]);
    s.px(cx + 1, cy + 1, HR[3]); s.px(cx + 2, cy + 1, HR[2]);
    s.outline(INK);
    if (f >= 1) {
      // Crisp trailing rubble dust specks above falling boulder (never attached like ears)
      s.px(6 + f, 1, st[3]);
      s.px(15 - f, 0, st[4]);
      s.px(11 + f, 1, st[2]);
    }
    return s;
  });
  writeStrip(manifest, {
    id: 'HAZ_FallingRock', relPath: `${dir}/HAZ_FallingRock.png`, category: 'Hazard',
    notes: 'Large outlined falling boulder with danger crack & tumble frames (3f, 24x24)',
  }, rockFrames);

  // 5. Falling Ice (16x24, 3f — Frozen Abyss hazard per GDD §8)
  const iceFrames = [0, 1, 2].map((f) => {
    const s = createSpriteBuf(16, 24);
    const ac = BIOMES.FrozenAbyss.accent;
    const shake = f === 0 ? 0 : f === 1 ? -1 : 1;
    for (let y = 2; y < 22; y++) {
      const t = (y - 2) / 20;
      const hw = Math.max(0.5, (1 - t) * 4.5);
      for (let x = Math.round(8 + shake - hw); x <= Math.round(8 + shake + hw); x++) {
        let col = x < 8 + shake ? ac[3] : x === 8 + shake ? ac[2] : ac[1];
        if (x === Math.round(8 + shake - hw)) col = ac[4];
        if (y >= 19) col = PURE_WHITE; // razor bright tip
        s.px(x, y, col);
      }
    }
    s.vline(7 + shake, 4 + f * 2, 8 + f * 2, PURE_WHITE);
    s.outline(INK);
    return s;
  });
  writeStrip(manifest, {
    id: 'HAZ_FallingIce', relPath: `${dir}/HAZ_FallingIce.png`, category: 'Hazard', biome: 'FrozenAbyss',
    notes: 'Frozen Abyss falling ice spear hazard (3f, 16x24)',
  }, iceFrames);

  // 6. Moving Platform (48x12, 2f — crisp steel hover deck, bright amber end bumpers, chasing cyan motion cues)
  const movFrames = [0, 1].map((f) => {
    const s = createSpriteBuf(48, 12);
    // Crisp dark ink outer frame on deck sides/bottom
    s.rect(0, 1, 48, 7, INK);
    // Metallic steel deck (rows 0..6)
    s.rect(1, 0, 46, 7, ST[2]);
    s.hline(2, 45, 0, PURE_WHITE);
    s.hline(1, 46, 1, ST[4]);
    s.hline(1, 46, 2, ST[3]);
    s.hline(1, 46, 6, DM[1]);
    s.hline(1, 46, 7, INK);
    // High-visibility amber-gold beveled end bumpers so exact edges stand out while sliding horizontally
    s.rect(1, 1, 4, 5, RAMPS.GOLD[3]);
    s.vline(1, 1, 5, RAMPS.GOLD[4]);
    s.px(2, 1, PURE_WHITE);
    s.vline(4, 1, 5, RAMPS.GOLD[1]);
    s.rect(43, 1, 4, 5, RAMPS.GOLD[3]);
    s.vline(46, 1, 5, RAMPS.GOLD[4]);
    s.px(45, 1, PURE_WHITE);
    s.vline(43, 1, 5, RAMPS.GOLD[1]);
    // Recessed dark mechanical motion-light strip (rows 3..5) with chasing cyan/white directional beacons
    s.rect(6, 3, 36, 3, INK);
    for (let i = 0; i < 6; i++) {
      const lx = 8 + i * 6;
      const lit = (i % 2) === f;
      s.rect(lx, 3, 3, 2, lit ? CY[3] : CY[0]);
      if (lit) {
        s.px(lx + 1, 3, PURE_WHITE);
        s.px(lx + 1, 4, CY[4]);
      }
    }
    // Distinct underside hover thruster housings & bright pulsing cyan-white exhaust jets (rows 8..11)
    for (const tx of [9, 33]) {
      s.rect(tx, 8, 6, 2, INK);
      s.rect(tx + 1, 8, 4, 1, ST[3]);
      s.rect(tx + 2, 9, 2, 2 + f, CY[3]);
      s.px(tx + 2, 9, PURE_WHITE);
      if (f === 1) s.px(tx + 3, 10, CY[4]);
    }
    return s;
  });
  writeStrip(manifest, {
    id: 'HAZ_MovingPlatform', relPath: `${dir}/HAZ_MovingPlatform.png`, category: 'Hazard',
    notes: 'Horizontal moving mechanical hover platform with gold bumpers, chasing lights & pulsing jets (2f, 48x12)',
  }, movFrames);

  // 7. Crumbling Platform (48x8, 4f — distinct warm weathered ochre/sandstone with bold fractured cracks)
  const CRUM = [0x3D2E22, 0x6B543F, 0x9C7F5F, 0xCEB48B, 0xF5E5C6];
  const crumFrames = [0, 1, 2, 3].map((f) => {
    const s = createSpriteBuf(48, 8);
    for (let y = 0; y < 8; y++) {
      for (let x = 0; x < 48; x++) {
        if ((x === 0 || x === 47) && (y === 0 || y === 7)) continue;
        if ((x === 1 || x === 46) && y === 7) continue;

        // Distinct chipped/notched silhouette even on frame 0 so players immediately recognize fragility
        if (y === 0 && (x === 13 || x === 27 || x === 38)) continue;
        if (y === 7 && (x === 11 || x === 29 || x === 36)) continue;

        // Stage 3 splits into 4 visibly separated tumbling chunks
        if (f === 3) {
          const gap = (x >= 11 && x <= 14) || (x >= 24 && x <= 28) || (x >= 36 && x <= 39);
          if (gap) continue;
          const drop = (x < 12 ? 1 : x < 26 ? 2 : x < 38 ? 0 : 2);
          if (y < drop) continue;
        }
        const shakeY = f === 2 && ((x >> 3) & 1) ? 1 : 0;
        const yy = y + shakeY;
        if (yy >= 8) continue;

        let col;
        if (x === 0 || x === 47 || yy === 7) {
          col = INK;
        } else if (yy === 0) {
          col = CRUM[4];
        } else if (yy === 1) {
          col = (x === 1 || x === 46) ? CRUM[4] : CRUM[3];
        } else if (yy === 6) {
          col = CRUM[0];
        } else if (x === 1 || x === 46) {
          col = CRUM[3];
        } else {
          col = ((x + yy * 3) % 7 === 0) ? CRUM[1] : CRUM[2];
        }

        // Bold jagged fracture zigzags with bright sheared sandstone rim highlight right beside each crack!
        const c1 = x - (13 + Math.round(yy * 0.45) - ((yy & 1) ? 1 : 0));
        const c2 = x - (27 - Math.round(yy * 0.5) + ((yy & 1) ? 1 : 0));
        const c3 = x - (38 + Math.round(yy * 0.35) - ((yy & 1) ? 1 : 0));
        const crackHalf = f === 0 ? 0.55 : f === 1 ? 0.95 : 1.15;
        const onCrack = Math.abs(c1) < crackHalf || Math.abs(c2) < crackHalf || Math.abs(c3) < crackHalf;
        const nextToCrack = Math.abs(c1 - 1) < 0.6 || Math.abs(c2 + 1) < 0.6 || Math.abs(c3 - 1) < 0.6;

        if (onCrack) {
          if (f === 2 && yy >= 2 && yy <= 5) continue; // open fissures right before collapse
          col = INK;
        } else if (nextToCrack && yy >= 1 && yy <= 5 && col !== INK) {
          col = CRUM[4]; // bright sheared fracture highlight makes cracks pop on mobile screens!
        }

        s.px(x, yy, col);
      }
    }
    return s;
  });
  writeStrip(manifest, {
    id: 'HAZ_CrumblingPlatform', relPath: `${dir}/HAZ_CrumblingPlatform.png`, category: 'Hazard',
    notes: 'Weathered fractured sandstone crumbling platform with bold cracks & breakdown sequence (4f, 48x8)',
  }, crumFrames);

  // 8. Acid Pool (16x16, 4f — horizontally tileable bright green animated surface!)
  const acidFrames = [0, 1, 2, 3].map((f) => {
    const s = createSpriteBuf(16, 16);
    const phase = (f * Math.PI) / 2;
    for (let x = 0; x < 16; x++) {
      const waveY = 3 + Math.round(Math.sin((x / 16) * Math.PI * 2 + phase) * 1.1);
      for (let y = waveY; y < 16; y++) {
        const d = y - waveY;
        let col = d === 0 ? AC[4] : d === 1 ? AC[3] : d <= 4 ? AC[2] : d <= 9 ? AC[1] : AC[0];
        // Swirling toxic sub-surface currents (horizontally periodic!)
        if (d >= 3 && d <= 8 && (((x + f * 4 + y * 2) % 16) < 3)) col = AC[2];
        s.px(x, y, col);
      }
    }
    // Animated popping acid bubbles rising above surface
    const bx1 = (4 + f * 4) % 16;
    const by1 = [2, 1, 0, 2][f];
    s.rect(bx1, by1, 2, 2, AC[3]);
    s.px(bx1, by1, AC[4]);
    const bx2 = (12 + f * 4) % 16;
    const by2 = [1, 2, 1, 0][f];
    s.px(bx2, by2, AC[4]);
    return s;
  });
  writeStrip(manifest, {
    id: 'HAZ_AcidPool', relPath: `${dir}/HAZ_AcidPool.png`, category: 'Hazard',
    tileable: 'horizontal',
    notes: 'Bright green bubbling toxic acid pool surface (4f, 16x16, seamless horizontal tile)',
  }, acidFrames);

  // 9. Crushing Wall (32x32, 2f — dark mechanical piston block with warning chevrons & crushing teeth)
  const crushFrames = [0, 1].map((f) => {
    const s = createSpriteBuf(32, 32);
    // Heavy dark mechanical chassis (x=0..27)
    s.rect(0, 1, 27, 30, DM[1]);
    s.hline(0, 26, 1, ST[3]);
    s.hline(0, 26, 30, DM[0]);
    // Recessed mechanical hydraulic piston plate
    s.rect(2, 4, 18, 24, DM[2]);
    s.rect(4, 6, 14, 20, DM[1]);
    // Corner iron rivets
    for (const [rx, ry] of [[3, 5], [18, 5], [3, 26], [18, 26]]) s.px(rx, ry, ST[4]);
    // High-contrast hazard red/gold diagonal warning stripe band (cols 21..25)
    for (let y = 3; y < 29; y++) {
      for (let x = 21; x <= 25; x++) {
        const stripe = ((x + y) % 8) < 4;
        s.px(x, y, stripe ? (f ? HR[3] : HR[2]) : DM[0]);
      }
    }
    // Active danger core light in center
    s.rect(8, 12, 6, 8, DM[0]);
    s.rect(9, 13, 4, 6, f ? HR[3] : HR[1]);
    if (f) s.rect(10, 14, 2, 4, HR[4]);
    // Steel crushing teeth along right face (x=27..31)
    for (let ty = 2; ty < 28; ty += 6) {
      s.rect(27, ty, 3, 4, ST[2]);
      s.hline(27, 30, ty, ST[4]);
      s.rect(30, ty + 1, 2, 2, ST[4]);
      s.px(31, ty + 1, PURE_WHITE);
    }
    s.outline(INK);
    return s;
  });
  writeStrip(manifest, {
    id: 'HAZ_CrushingWall', relPath: `${dir}/HAZ_CrushingWall.png`, category: 'Hazard',
    notes: 'Dark mechanical crushing wall block with red danger chevrons & steel teeth (2f, 32x32)',
  }, crushFrames);
}
