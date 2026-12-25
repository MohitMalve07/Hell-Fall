#!/usr/bin/env node
// @ts-check
// Renders all 4 HELL FALL biomes at native 180x320 gameplay scale through Pixel-Core's live WebGL2
// deferred-lighting renderer (via shot.mjs --strict), then stitches them into a single labeled
// 3x comparison sheet at Pixel-core/hellfall-generator/review/06_webgl2_four_biomes_gameplay_scale.png.

import { spawnSync } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { createImage, fillRect, drawText, loadImage, resizeNearest, saveImage } from '../.agents/skills/pixelcore/scripts/lib/image.mjs';
import { blitRGBA, PROJECT_ROOT, REVIEW_ROOT } from './lib/canvas.mjs';

const SKILL_SCRIPTS = path.join(PROJECT_ROOT, 'Pixel-core', '.agents', 'skills', 'pixelcore', 'scripts');
const SHOT_MJS = path.join(SKILL_SCRIPTS, 'shot.mjs');
const SERVE_MJS = path.join(SKILL_SCRIPTS, 'serve.mjs');
const PORT = '8412';
const BIOMES = ['ForgottenCaverns', 'MagmaDepths', 'FrozenAbyss', 'AncientRuins'];

const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'hellfall-webgl2-'));
const env = { ...process.env, PX_PORT: PORT };

try {
  // Start serve.mjs for PROJECT_ROOT so /Assets/Art/... and /Pixel-core/... resolve cleanly
  const srv = spawnSync(process.execPath, [SERVE_MJS, '--port', PORT, '--detach'], {
    cwd: PROJECT_ROOT, env, encoding: 'utf8',
  });
  if (srv.status !== 0) throw new Error(`serve.mjs failed: ${srv.stderr || srv.stdout}`);

  const captured = [];
  for (const biome of BIOMES) {
    const outPng = path.join(tmpDir, `${biome}.png`);
    const url = `Pixel-core/hellfall-generator/scene/index.html`;
    console.log(`Capturing Pixel-Core WebGL2 180x320 mockup: ${biome}...`);
    const res = spawnSync(process.execPath, [
      SHOT_MJS, url, '--out', outPng, '--params', `biome=${biome}`, '--t', '0', '--strict',
    ], { cwd: PROJECT_ROOT, env, encoding: 'utf8' });
    process.stdout.write(res.stdout || '');
    process.stderr.write(res.stderr || '');
    if (res.status !== 0) throw new Error(`shot.mjs failed for ${biome} (exit ${res.status})`);
    captured.push({ biome, img: loadImage(outPng) });
  }

  // Build 2x upscaled side-by-side 4-biome comparison sheet + 1x native strip below
  const scale = 2;
  const pad = 16;
  const headerH = 28;
  const labelH = 18;
  const cw = 180 * scale;
  const ch = 320 * scale;
  const sheetW = pad + (cw + pad) * BIOMES.length;
  const sheetH = headerH + pad + labelH + ch + pad;

  const sheet = createImage(sheetW, sheetH, [10, 12, 24, 255]);
  fillRect(sheet, 0, 0, sheetW, headerH, [22, 28, 52, 255]);
  drawText(sheet, 12, 10, 'HELL FALL — Pixel-Core WebGL2 Deferred Lighting Verification (180x320 native, shown at 2x)', [240, 233, 255, 255]);

  for (let i = 0; i < captured.length; i++) {
    const { biome, img } = captured[i];
    const x = pad + i * (cw + pad);
    const y = headerH + pad;
    drawText(sheet, x, y + 4, `${biome} (180x320)`, [98, 216, 232, 255]);
    const up = resizeNearest(img, cw, ch);
    blitRGBA(sheet, up, x, y + labelH);
    // Crisp 1px frame border
    fillRect(sheet, x - 1, y + labelH - 1, cw + 2, 1, [69, 68, 95, 255]);
    fillRect(sheet, x - 1, y + labelH + ch, cw + 2, 1, [69, 68, 95, 255]);
    fillRect(sheet, x - 1, y + labelH - 1, 1, ch + 2, [69, 68, 95, 255]);
    fillRect(sheet, x + cw, y + labelH - 1, 1, ch + 2, [69, 68, 95, 255]);
  }

  const outSheet = path.join(REVIEW_ROOT, '06_webgl2_four_biomes_gameplay_scale.png');
  saveImage(outSheet, sheet);
  console.log(`Saved 4-biome WebGL2 verification sheet: ${outSheet}`);
} finally {
  spawnSync(process.execPath, [SERVE_MJS, '--stop', '--port', PORT], { cwd: PROJECT_ROOT, env, encoding: 'utf8' });
  fs.rmSync(tmpDir, { recursive: true, force: true });
}
