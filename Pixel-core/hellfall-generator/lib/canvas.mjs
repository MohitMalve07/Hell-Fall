// @ts-check
// Pixel-Core sprite & spritesheet authoring bridge.
// Wraps Pixel-Core's PixelBuf, propOutline, propRim, tone steppers, and PNG encoder
// to export crisp, zero-AA, transparent RGBA PNG sprites and aligned horizontal spritesheets.

import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { PixelBuf } from '../../.agents/skills/pixelcore/assets/engine/gfx/pixelbuf.js';
import { Z } from '../../.agents/skills/pixelcore/assets/engine/gfx/depth.js';
import { propOutline, propRim } from '../../.agents/skills/pixelcore/assets/engine/paint/prop.js';
import { createStepper, rampAt } from '../../.agents/skills/pixelcore/assets/engine/paint/tone.js';
import { saveImage } from '../../.agents/skills/pixelcore/scripts/lib/image.mjs';
import { INK, RAMPS } from './palettes.mjs';

const HERE = path.dirname(fileURLToPath(import.meta.url));
export const GENERATOR_ROOT = path.resolve(HERE, '..');
export const PROJECT_ROOT = path.resolve(GENERATOR_ROOT, '..', '..');
export const ART_ROOT = path.join(PROJECT_ROOT, 'Assets', 'Art');
export const REVIEW_ROOT = path.join(GENERATOR_ROOT, 'review');

/**
 * Create a Pixel-Core PixelBuf configured for sprite authoring.
 * Also supports an optional per-pixel alpha override map (for soft VFX / glows / foreground fade).
 */
export function createSpriteBuf(w, h, z = Z.ACTOR) {
  const pb = new PixelBuf(w, h);
  pb.brush({ z, occ: 0, emis: 0, nx: 0, ny: 0, ztest: false });
  /** @type {Uint8Array | null} */
  let alpha = null;
  const ensureAlpha = () => {
    if (!alpha) {
      alpha = new Uint8Array(w * h);
      for (let i = 0; i < w * h; i++) if (pb.aux[i * 4] !== 0) alpha[i] = 255;
    }
    return alpha;
  };
  return {
    pb,
    w,
    h,
    get alpha() { return alpha; },
    px(x, y, color, a = 255) {
      x |= 0; y |= 0;
      if (x < 0 || y < 0 || x >= w || y >= h) return;
      if (a <= 0) { pb.erase(x, y); if (alpha) alpha[y * w + x] = 0; return; }
      if (a < 255) {
        const am = ensureAlpha();
        // Straight alpha-over if destination already exists
        if (pb.has(x, y) && am[y * w + x] > 0) {
          const i = (y * w + x) * 4;
          const sa = a / 255, da = am[y * w + x] / 255;
          const oa = sa + da * (1 - sa);
          if (oa > 0) {
            const sr = (color >> 16) & 255, sg = (color >> 8) & 255, sb = color & 255;
            const r = Math.round((sr * sa + pb.albedo[i] * da * (1 - sa)) / oa);
            const g = Math.round((sg * sa + pb.albedo[i + 1] * da * (1 - sa)) / oa);
            const b = Math.round((sb * sa + pb.albedo[i + 2] * da * (1 - sa)) / oa);
            pb.put(x, y, (r << 16) | (g << 8) | b);
            am[y * w + x] = Math.round(oa * 255);
          }
          return;
        }
        pb.put(x, y, color);
        am[y * w + x] = a;
        return;
      }
      pb.put(x, y, color);
      if (alpha) alpha[y * w + x] = 255;
    },
    rect(x, y, rw, rh, color, a = 255) {
      for (let j = 0; j < rh; j++) for (let i = 0; i < rw; i++) this.px(x + i, y + j, color, a);
    },
    hline(x0, x1, y, color, a = 255) {
      const a0 = Math.min(x0, x1) | 0, a1 = Math.max(x0, x1) | 0;
      for (let x = a0; x <= a1; x++) this.px(x, y, color, a);
    },
    vline(x, y0, y1, color, a = 255) {
      const a0 = Math.min(y0, y1) | 0, a1 = Math.max(y0, y1) | 0;
      for (let y = a0; y <= a1; y++) this.px(x, y, color, a);
    },
    disc(cx, cy, r, color, a = 255) {
      const x0 = Math.floor(cx - r), x1 = Math.ceil(cx + r);
      const y0 = Math.floor(cy - r), y1 = Math.ceil(cy + r);
      for (let y = y0; y <= y1; y++) {
        for (let x = x0; x <= x1; x++) {
          const dx = x + 0.5 - cx, dy = y + 0.5 - cy;
          if (dx * dx + dy * dy <= r * r) this.px(x, y, color, a);
        }
      }
    },
    ellipse(cx, cy, rx, ry, color, a = 255) {
      if (rx <= 0 || ry <= 0) return;
      const x0 = Math.floor(cx - rx), x1 = Math.ceil(cx + rx);
      const y0 = Math.floor(cy - ry), y1 = Math.ceil(cy + ry);
      for (let y = y0; y <= y1; y++) {
        for (let x = x0; x <= x1; x++) {
          const dx = (x + 0.5 - cx) / rx, dy = (y + 0.5 - cy) / ry;
          if (dx * dx + dy * dy <= 1) this.px(x, y, color, a);
        }
      }
    },
    /** Stamp an ASCII pixel-art matrix at (ox, oy). '.' and ' ' are transparent. */
    matrix(rows, map, ox = 0, oy = 0, flipX = false) {
      for (let y = 0; y < rows.length; y++) {
        const row = rows[y];
        const rw = row.length;
        for (let x = 0; x < rw; x++) {
          const ch = row[x];
          if (ch === '.' || ch === ' ') continue;
          const col = map[ch];
          if (col === undefined || col === null) continue;
          const dx = flipX ? ox + (rw - 1 - x) : ox + x;
          if (Array.isArray(col)) this.px(dx, oy + y, col[0], col[1]);
          else this.px(dx, oy + y, col, 255);
        }
      }
    },
    /** Apply Pixel-Core propOutline (1px crisp dark silhouette outline around solid pixels). */
    outline(color = INK, opts = {}) {
      propOutline(pb, color, { mode: 'outer', sides: 'all', corners: false, ...opts });
      if (alpha) {
        for (let i = 0; i < w * h; i++) if (pb.aux[i * 4] !== 0 && alpha[i] === 0) alpha[i] = 255;
      }
    },
    /** Apply Pixel-Core propRim (top-left directional rim highlight & shadow belly). */
    rim(ramps, opts = {}) {
      const step = createStepper(ramps);
      propRim(pb, step, { lightX: -1, lightY: -1, steps: 1, shade: 1, ...opts });
    },
    /** Replace all solid non-outline pixels with a flash color (for hurt frames). */
    flash(flashColor = 0xFFFFFF, accentColor = 0xFF465F) {
      for (let y = 0; y < h; y++) {
        for (let x = 0; x < w; x++) {
          if (!pb.has(x, y)) continue;
          const c = pb.colorAt(x, y);
          if (c === INK) { pb.tint(x, y, accentColor); continue; }
          pb.tint(x, y, flashColor);
        }
      }
    },
    /** Convert PixelBuf to exact RGBA8 image ({ width, height, data }). */
    toImage(opaqueBg = null) {
      return pixelBufToRGBA(pb, { alpha, opaqueBg });
    },
  };
}

/**
 * Convert a Pixel-Core PixelBuf directly to an RGBA8 image object.
 * Empty geometry cells (aux[i*4] === 0) become alpha = 0 (clean transparency) unless opaqueBg is given.
 */
export function pixelBufToRGBA(pb, opts = {}) {
  const { w, h, albedo, aux } = pb;
  const { alpha = null, opaqueBg = null } = opts;
  const data = new Uint8Array(w * h * 4);
  const bgR = opaqueBg !== null ? (opaqueBg >> 16) & 255 : 0;
  const bgG = opaqueBg !== null ? (opaqueBg >> 8) & 255 : 0;
  const bgB = opaqueBg !== null ? opaqueBg & 255 : 0;
  for (let i = 0; i < w * h; i++) {
    const k = i * 4;
    if (aux[k] !== 0) {
      data[k]     = albedo[k];
      data[k + 1] = albedo[k + 1];
      data[k + 2] = albedo[k + 2];
      data[k + 3] = alpha ? alpha[i] : 255;
    } else if (opaqueBg !== null) {
      data[k]     = bgR;
      data[k + 1] = bgG;
      data[k + 2] = bgB;
      data[k + 3] = 255;
    }
  }
  return { width: w, height: h, data };
}

/** Blit one RGBA image onto another using alpha-over blending */
export function blitRGBA(dst, src, dx = 0, dy = 0) {
  dx |= 0; dy |= 0;
  for (let y = 0; y < src.height; y++) {
    const ty = dy + y;
    if (ty < 0 || ty >= dst.height) continue;
    for (let x = 0; x < src.width; x++) {
      const tx = dx + x;
      if (tx < 0 || tx >= dst.width) continue;
      const si = (y * src.width + x) * 4;
      const sa = src.data[si + 3];
      if (sa === 0) continue;
      const di = (ty * dst.width + tx) * 4;
      if (sa === 255 || dst.data[di + 3] === 0) {
        dst.data[di]     = src.data[si];
        dst.data[di + 1] = src.data[si + 1];
        dst.data[di + 2] = src.data[si + 2];
        dst.data[di + 3] = sa;
      } else {
        const a = sa / 255, da = dst.data[di + 3] / 255;
        const oa = a + da * (1 - a);
        dst.data[di]     = Math.round((src.data[si] * a + dst.data[di] * da * (1 - a)) / oa);
        dst.data[di + 1] = Math.round((src.data[si + 1] * a + dst.data[di + 1] * da * (1 - a)) / oa);
        dst.data[di + 2] = Math.round((src.data[si + 2] * a + dst.data[di + 2] * da * (1 - a)) / oa);
        dst.data[di + 3] = Math.round(oa * 255);
      }
    }
  }
}

/** Pack N equal-sized RGBA frames into a horizontal Unity spritesheet: (fw * N) x fh */
export function packHorizontalStrip(frames, fw, fh) {
  const n = frames.length;
  const out = { width: fw * n, height: fh, data: new Uint8Array(fw * n * fh * 4) };
  for (let i = 0; i < n; i++) {
    const f = frames[i];
    if (f.width !== fw || f.height !== fh) {
      throw new Error(`packHorizontalStrip: frame ${i} is ${f.width}x${f.height}, expected ${fw}x${fh}`);
    }
    blitRGBA(out, f, i * fw, 0);
  }
  return out;
}

/** Pack cols x rows tiles into a grid tileset: (cols * tw) x (rows * th) */
export function packGrid(tiles, cols, rows, tw, th) {
  const out = { width: cols * tw, height: rows * th, data: new Uint8Array(cols * tw * rows * th * 4) };
  for (let r = 0; r < rows; r++) {
    for (let c = 0; c < cols; c++) {
      const idx = r * cols + c;
      if (idx >= tiles.length || !tiles[idx]) continue;
      blitRGBA(out, tiles[idx], c * tw, r * th);
    }
  }
  return out;
}

/** Export an RGBA image to Assets/Art/<relPath> and record its metadata in the manifest list. */
export function writeAsset(manifest, spec, img) {
  const fullPath = path.join(ART_ROOT, spec.relPath);
  saveImage(fullPath, img);
  const fw = spec.frameWidth ?? img.width;
  const fh = spec.frameHeight ?? img.height;
  const cols = spec.cols ?? Math.round(img.width / fw);
  const rows = spec.rows ?? Math.round(img.height / fh);
  const entry = {
    id: spec.id,
    name: path.basename(spec.relPath),
    relPath: 'Assets/Art/' + spec.relPath.replace(/\\/g, '/'),
    category: spec.category,
    biome: spec.biome ?? 'Shared',
    width: img.width,
    height: img.height,
    frameWidth: fw,
    frameHeight: fh,
    cols,
    rows,
    frameCount: spec.frameCount ?? (cols * rows),
    layout: (cols * rows) > 1 ? (rows > 1 ? 'grid' : 'horizontal_strip') : 'single',
    opaque: !!spec.opaque,
    allowSoftAlpha: !!spec.allowSoftAlpha,
    tileable: spec.tileable ?? 'none', // 'none' | 'horizontal' | 'vertical' | 'grid'
    pivot: spec.pivot ?? 'center',
    ppu: spec.ppu ?? 16,
    notes: spec.notes ?? '',
    status: 'generated',
  };
  manifest.push(entry);
  return entry;
}

/** Helper for exporting a horizontal spritesheet of SpriteBufs or RGBA images */
export function writeStrip(manifest, spec, frames) {
  const imgs = frames.map((f) => (typeof f.toImage === 'function' ? f.toImage() : f));
  const fw = imgs[0].width, fh = imgs[0].height;
  const sheet = packHorizontalStrip(imgs, fw, fh);
  return writeAsset(manifest, {
    ...spec,
    frameWidth: fw,
    frameHeight: fh,
    cols: imgs.length,
    rows: 1,
    frameCount: imgs.length,
  }, sheet);
}

/** Deterministic periodic value noise along Y (period H) for seamless vertical tiling */
export function periodicNoise2D(x, y, periodY, seed = 1) {
  const hash = (ix, iy) => {
    const py = ((iy % periodY) + periodY) % periodY;
    let h = Math.imul(ix | 0, 374761393) ^ Math.imul(py | 0, 668265263) ^ Math.imul(seed | 0, 1442695041);
    h = Math.imul(h ^ (h >>> 13), 1274126177);
    return ((h ^ (h >>> 16)) >>> 0) / 4294967295;
  };
  const x0 = Math.floor(x), y0 = Math.floor(y);
  const fx = x - x0, fy = y - y0;
  const u = fx * fx * (3 - 2 * fx), v = fy * fy * (3 - 2 * fy);
  const a = hash(x0, y0), b = hash(x0 + 1, y0);
  const c = hash(x0, y0 + 1), d = hash(x0 + 1, y0 + 1);
  return (a * (1 - u) + b * u) * (1 - v) + (c * (1 - u) + d * u) * v;
}

/** Deterministic periodic value noise along X (period W) for seamless horizontal tiling */
export function periodicNoiseX(x, y, periodX, seed = 1) {
  const hash = (ix, iy) => {
    const px = ((ix % periodX) + periodX) % periodX;
    let h = Math.imul(px | 0, 374761393) ^ Math.imul(iy | 0, 668265263) ^ Math.imul(seed | 0, 1442695041);
    h = Math.imul(h ^ (h >>> 13), 1274126177);
    return ((h ^ (h >>> 16)) >>> 0) / 4294967295;
  };
  const x0 = Math.floor(x), y0 = Math.floor(y);
  const fx = x - x0, fy = y - y0;
  const u = fx * fx * (3 - 2 * fx), v = fy * fy * (3 - 2 * fy);
  const a = hash(x0, y0), b = hash(x0 + 1, y0);
  const c = hash(x0, y0 + 1), d = hash(x0 + 1, y0 + 1);
  return (a * (1 - u) + b * u) * (1 - v) + (c * (1 - u) + d * u) * v;
}

/** Export Pixel-Core helpers directly for generators */
export { PixelBuf, Z, propOutline, propRim, createStepper, rampAt, RAMPS, INK };
