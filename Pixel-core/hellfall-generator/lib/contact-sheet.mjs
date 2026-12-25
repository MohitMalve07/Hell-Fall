// @ts-check
// Generates 4x nearest-neighbor visual review contact sheets using Pixel-Core's image helpers.
// Saved ONLY under Pixel-core/hellfall-generator/review/ so Unity never imports review sheets.

import path from 'node:path';
import { createImage, fillRect, drawText, loadImage, resizeNearest, saveImage } from '../../.agents/skills/pixelcore/scripts/lib/image.mjs';
import { blitRGBA, PROJECT_ROOT, REVIEW_ROOT } from './canvas.mjs';

function fillChecker(img, x, y, w, h, cell = 4) {
  const c1 = [20, 24, 46, 255];
  const c2 = [28, 33, 60, 255];
  for (let j = 0; j < h; j++) {
    for (let i = 0; i < w; i++) {
      const c = (((i / cell) | 0) + ((j / cell) | 0)) & 1 ? c1 : c2;
      const o = ((y + j) * img.width + (x + i)) * 4;
      img.data[o] = c[0]; img.data[o + 1] = c[1]; img.data[o + 2] = c[2]; img.data[o + 3] = 255;
    }
  }
}

/**
 * Render a clean labeled contact sheet for a list of manifest entries.
 * Shows every asset upscaled by integer nearest-neighbor `scale`, over a dark cavern checker backdrop,
 * with crisp frame-boundary tick marks for spritesheets.
 */
export function buildContactSheet(title, entries, outFilename, opts = {}) {
  const scale = opts.scale ?? 4;
  const maxRowW = opts.maxWidth ?? 1280;
  const pad = 16;
  const headerH = 28;
  const labelH = 18;

  const items = entries.map((e) => {
    const abs = path.join(PROJECT_ROOT, e.relPath);
    const raw = loadImage(abs);
    const s = e.width >= 180 ? (opts.largeScale ?? 2) : scale;
    const up = resizeNearest(raw, raw.width * s, raw.height * s);
    const label = `${e.id} (${e.width}x${e.height}${e.frameCount > 1 ? ` ${e.frameCount}f` : ''})`;
    const minW = Math.max(up.width + 12, label.length * 6 + 12);
    return { entry: e, up, s, label, boxW: minW, boxH: up.height + labelH + 12 };
  });

  // Pack into rows
  const rows = [];
  let cur = [], curW = pad, curH = 0;
  for (const it of items) {
    if (cur.length > 0 && curW + it.boxW + pad > maxRowW) {
      rows.push({ items: cur, h: curH });
      cur = []; curW = pad; curH = 0;
    }
    cur.push(it);
    curW += it.boxW + pad;
    if (it.boxH > curH) curH = it.boxH;
  }
  if (cur.length > 0) rows.push({ items: cur, h: curH });

  const sheetW = Math.min(maxRowW, Math.max(480, ...rows.map((r) => pad + r.items.reduce((a, b) => a + b.boxW + pad, 0))));
  const sheetH = headerH + pad + rows.reduce((a, r) => a + r.h + pad, 0);
  const sheet = createImage(sheetW, sheetH, [10, 12, 24, 255]);

  fillRect(sheet, 0, 0, sheetW, headerH, [22, 28, 52, 255]);
  drawText(sheet, 10, 10, `${title} — ${entries.length} assets`, [240, 233, 255, 255]);

  let y = headerH + pad;
  for (const row of rows) {
    let x = pad;
    for (const it of row.items) {
      const e = it.entry;
      // Box background
      fillRect(sheet, x, y, it.boxW, it.boxH, [16, 19, 38, 255]);
      // Subtle border
      fillRect(sheet, x, y, it.boxW, 1, [69, 68, 95, 255]);
      fillRect(sheet, x, y + it.boxH - 1, it.boxW, 1, [69, 68, 95, 255]);
      fillRect(sheet, x, y, 1, it.boxH, [69, 68, 95, 255]);
      fillRect(sheet, x + it.boxW - 1, y, 1, it.boxH, [69, 68, 95, 255]);

      drawText(sheet, x + 6, y + 5, it.label, [240, 233, 255, 255]);

      const sx = x + 6;
      const sy = y + labelH + 4;
      fillChecker(sheet, sx, sy, it.up.width, it.up.height, Math.max(4, it.s * 2));
      blitRGBA(sheet, it.up, sx, sy);

      // Draw faint frame divider ticks above multi-frame spritesheets
      if (e.cols > 1) {
        const fw = e.frameWidth * it.s;
        for (let c = 1; c < e.cols; c++) {
          fillRect(sheet, sx + c * fw, sy - 2, 1, 2, [98, 216, 232, 255]);
          fillRect(sheet, sx + c * fw, sy + it.up.height, 1, 2, [98, 216, 232, 255]);
        }
      }
      x += it.boxW + pad;
    }
    y += row.h + pad;
  }

  const outPath = path.join(REVIEW_ROOT, outFilename);
  saveImage(outPath, sheet);
  return outPath;
}
