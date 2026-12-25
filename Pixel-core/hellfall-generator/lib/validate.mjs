// @ts-check
// Automated asset library validator using Pixel-Core's PNG decoder.
// Validates dimensions, frame counts & non-empty frames, alpha transparency hygiene,
// unique color discipline, and vertical/horizontal tile seam compatibility.

import fs from 'node:fs';
import path from 'node:path';
import { decodePNG } from '../../.agents/skills/pixelcore/scripts/lib/png.mjs';
import { PROJECT_ROOT } from './canvas.mjs';

function rowDiff(img, yA, yB) {
  let diff = 0, count = 0;
  for (let x = 0; x < img.width; x++) {
    const a = (yA * img.width + x) * 4;
    const b = (yB * img.width + x) * 4;
    const dr = Math.abs(img.data[a] - img.data[b]);
    const dg = Math.abs(img.data[a + 1] - img.data[b + 1]);
    const db = Math.abs(img.data[a + 2] - img.data[b + 2]);
    const da = Math.abs(img.data[a + 3] - img.data[b + 3]);
    diff += (dr + dg + db + da) / 4;
    count++;
  }
  return count ? diff / count : 0;
}

function colDiff(img, xA, xB, y0 = 0, y1 = img.height) {
  let diff = 0, count = 0;
  for (let y = y0; y < y1; y++) {
    const a = (y * img.width + xA) * 4;
    const b = (y * img.width + xB) * 4;
    const dr = Math.abs(img.data[a] - img.data[b]);
    const dg = Math.abs(img.data[a + 1] - img.data[b + 1]);
    const db = Math.abs(img.data[a + 2] - img.data[b + 2]);
    const da = Math.abs(img.data[a + 3] - img.data[b + 3]);
    diff += (dr + dg + db + da) / 4;
    count++;
  }
  return count ? diff / count : 0;
}

export function validateManifest(manifest) {
  const results = [];
  let totalErrors = 0;
  let totalWarnings = 0;

  const seenIds = new Set();
  const seenPaths = new Set();

  for (const e of manifest) {
    const errors = [];
    const warnings = [];
    const abs = path.join(PROJECT_ROOT, e.relPath);

    if (seenIds.has(e.id)) errors.push(`duplicate asset id: ${e.id}`);
    seenIds.add(e.id);
    if (seenPaths.has(e.relPath)) errors.push(`duplicate file path: ${e.relPath}`);
    seenPaths.add(e.relPath);

    if (!fs.existsSync(abs)) {
      errors.push(`file missing on disk: ${e.relPath}`);
      results.push({ id: e.id, relPath: e.relPath, errors, warnings });
      totalErrors += errors.length;
      continue;
    }

    const buf = fs.readFileSync(abs);
    const img = decodePNG(buf);

    // 1. Dimensions & spritesheet grid alignment
    if (img.width !== e.width || img.height !== e.height) {
      errors.push(`size mismatch: PNG is ${img.width}x${img.height}, manifest expects ${e.width}x${e.height}`);
    }
    if (e.width !== e.frameWidth * e.cols || e.height !== e.frameHeight * e.rows) {
      errors.push(`frame grid mismatch: ${e.width}x${e.height} != (${e.frameWidth}x${e.frameHeight}) * (${e.cols}x${e.rows})`);
    }

    // 2. Transparency & color hygiene
    let transparentPx = 0, softAlphaPx = 0, opaquePx = 0;
    const colors = new Set();
    for (let i = 0; i < img.width * img.height; i++) {
      const k = i * 4;
      const a = img.data[k + 3];
      if (a === 0) transparentPx++;
      else if (a === 255) {
        opaquePx++;
        colors.add((img.data[k] << 16) | (img.data[k + 1] << 8) | img.data[k + 2]);
      } else {
        softAlphaPx++;
        colors.add((img.data[k] << 16) | (img.data[k + 1] << 8) | img.data[k + 2]);
      }
    }

    if (e.opaque) {
      if (transparentPx > 0 || softAlphaPx > 0) {
        errors.push(`opaque asset has ${transparentPx} transparent / ${softAlphaPx} semi-transparent px`);
      }
    } else {
      if (transparentPx === 0 && e.tileable !== 'grid' && e.category !== 'UI') {
        warnings.push('non-opaque sprite has 0 transparent pixels');
      }
      if (!e.allowSoftAlpha && softAlphaPx > 0) {
        errors.push(`crisp pixel sprite has ${softAlphaPx} semi-transparent anti-aliased pixels`);
      }
    }

    // 3. Per-frame non-empty & pixel coverage check
    let emptyFrames = 0;
    for (let r = 0; r < e.rows; r++) {
      for (let c = 0; c < e.cols; c++) {
        const idx = r * e.cols + c;
        if (idx >= e.frameCount) continue;
        let nonZero = 0;
        for (let y = 0; y < e.frameHeight; y++) {
          for (let x = 0; x < e.frameWidth; x++) {
            const k = ((r * e.frameHeight + y) * img.width + (c * e.frameWidth + x)) * 4;
            if (img.data[k + 3] > 0) nonZero++;
          }
        }
        if (nonZero === 0) emptyFrames++;
      }
    }
    if (emptyFrames > 0) errors.push(`${emptyFrames} empty animation/tile frame(s)`);

    // 4. Tile seam compatibility check
    let seamMetric = null;
    if (e.tileable === 'vertical') {
      seamMetric = Number(rowDiff(img, 0, img.height - 1).toFixed(2));
      if (seamMetric > 18) warnings.push(`vertical seam delta is high (${seamMetric})`);
    } else if (e.tileable === 'horizontal') {
      // Check first frame horizontal wrap
      const f0 = {
        width: e.frameWidth, height: e.frameHeight,
        data: new Uint8Array(e.frameWidth * e.frameHeight * 4),
      };
      for (let y = 0; y < e.frameHeight; y++) {
        const s = (y * img.width) * 4;
        f0.data.set(img.data.subarray(s, s + e.frameWidth * 4), y * e.frameWidth * 4);
      }
      seamMetric = Number(colDiff(f0, 0, f0.width - 1).toFixed(2));
      if (seamMetric > 22) warnings.push(`horizontal seam delta is high (${seamMetric})`);
    } else if (e.tileable === 'platform_3slice') {
      // Middle 16px segment (cols 16..31) must wrap cleanly horizontally
      seamMetric = Number(colDiff(img, e.frameWidth, e.frameWidth * 2 - 1).toFixed(2));
      if (seamMetric > 24) warnings.push(`platform middle-tile seam delta is high (${seamMetric})`);
    }

    e.validation = {
      passed: errors.length === 0,
      bytes: buf.length,
      uniqueColors: colors.size,
      transparentRatio: Number((transparentPx / (img.width * img.height)).toFixed(3)),
      seamMetric,
      errors,
      warnings,
    };
    e.status = errors.length === 0 ? 'validated' : 'failed';

    totalErrors += errors.length;
    totalWarnings += warnings.length;
    results.push({ id: e.id, relPath: e.relPath, errors, warnings, uniqueColors: colors.size, seamMetric });
  }

  return {
    totalAssets: manifest.length,
    passed: manifest.filter((e) => e.status === 'validated').length,
    totalErrors,
    totalWarnings,
    results,
  };
}
