// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Generates the browser tab icons of the web UI into public/ from the Distill logo (the funnel and drop paths of
 * src/app/presentation/icons/icon-logo.component.ts), drawn as a badge like the vault extension's icon: a teal disc with a white
 * ring, funnel and drop, readable on light and dark tab strips. Writes favicon.svg, favicon.ico (one 32 px PNG inside) and
 * apple-touch-icon.png (180 px, opaque square because iOS paints transparent corners black). Pure Node (zlib), no image library.
 * Run with --check to compare the committed files with a fresh drawing (SVG text and decoded pixels) without writing anything.
 */
import { readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { crc32, deflateSync, inflateSync } from 'node:zlib';

const PUBLIC_FOLDER = join(dirname(fileURLToPath(import.meta.url)), '..', 'public');
const VIEW_BOX = 24;
const CENTRE = 12;
const DISC_RADIUS = 12;
const RING_RADIUS = 9.65;
const RING_WIDTH = 1;
const BADGE_COLOUR = [0x0e, 0x6e, 0x6b];
const MARK_COLOUR = [0xff, 0xff, 0xff];
const BADGE_HEX = '#0e6e6b';
const MARK_HEX = '#ffffff';
const FUNNEL_PATH = 'M7.25 7.5h9.5l-3.75 4.75v3.25h-2v-3.25L7.25 7.5z';
const DROP_PATH = 'M12 16.5c0 0 1 1.15 1 1.7a1 1 0 0 1-2 0c0-.55 1-1.7 1-1.7z';
const FUNNEL_POLYGON = [[7.25, 7.5], [16.75, 7.5], [13, 12.25], [13, 15.5], [11, 15.5], [11, 12.25]];
const DROP_TIP = [12, 16.5];
const DROP_RIGHT_CURVE = [[12, 16.5], [13, 17.65], [13, 18.2]];
const DROP_LEFT_CURVE = [[11, 17.65], [12, 16.5], [12, 16.5]];
const DROP_ARC_CENTRE = [12, 18.2];
const DROP_ARC_RADIUS = 1;
const CURVE_STEPS = 24;
const SAMPLES_PER_AXIS = 8;
const FAVICON_SIZE = 32;
const TOUCH_ICON_SIZE = 180;
const FILE_SVG = 'favicon.svg';
const FILE_ICO = 'favicon.ico';
const FILE_TOUCH_ICON = 'apple-touch-icon.png';
const PNG_SIGNATURE = Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]);
const PNG_BIT_DEPTH = 8;
const PNG_COLOUR_TYPE_RGBA = 6;
const RGBA_BYTES = 4;
const ICO_HEADER_BYTES = 6;
const ICO_ENTRY_BYTES = 16;
const ICO_TYPE_ICON = 1;
const ICO_BITS_PER_PIXEL = 32;
const MAX_CHANNEL = 255;
const PIXEL_CENTRE = 0.5;
const DEFLATE_LEVEL = 9;
const UINT32_BYTES = 4;
const CHUNK_TYPE_BYTES = 4;
const CHUNK_DATA_OFFSET = UINT32_BYTES + CHUNK_TYPE_BYTES;
const CHUNK_OVERHEAD_BYTES = CHUNK_DATA_OFFSET + UINT32_BYTES;
const IHDR_BYTES = 13;
const IHDR_HEIGHT_OFFSET = 4;
const IHDR_BIT_DEPTH_OFFSET = 8;
const IHDR_COLOUR_TYPE_OFFSET = 9;
const ICO_TYPE_OFFSET = 2;
const ICO_COUNT_OFFSET = 4;
const ICO_WIDTH_OFFSET = 6;
const ICO_HEIGHT_OFFSET = 7;
const ICO_PLANES_OFFSET = 10;
const ICO_BIT_COUNT_OFFSET = 12;
const ICO_SIZE_OFFSET = 14;
const ICO_IMAGE_OFFSET_OFFSET = 18;
const ICO_DIRECTORY_BYTES = ICO_HEADER_BYTES + ICO_ENTRY_BYTES;

function cubic(start, controls, t) {
  const [c1, c2, end] = controls;
  const u = 1 - t;
  return [0, 1].map(
    (axis) => u * u * u * start[axis] + 3 * u * u * t * c1[axis] + 3 * u * t * t * c2[axis] + t * t * t * end[axis],
  );
}

function dropPolygon() {
  const points = [];
  for (let step = 0; step <= CURVE_STEPS; step++) points.push(cubic(DROP_TIP, DROP_RIGHT_CURVE, step / CURVE_STEPS));
  for (let step = 1; step < CURVE_STEPS; step++) {
    const angle = (Math.PI * step) / CURVE_STEPS;
    points.push([DROP_ARC_CENTRE[0] + DROP_ARC_RADIUS * Math.cos(angle), DROP_ARC_CENTRE[1] + DROP_ARC_RADIUS * Math.sin(angle)]);
  }
  const leftStart = [DROP_ARC_CENTRE[0] - DROP_ARC_RADIUS, DROP_ARC_CENTRE[1]];
  for (let step = 0; step <= CURVE_STEPS; step++) points.push(cubic(leftStart, DROP_LEFT_CURVE, step / CURVE_STEPS));
  return points;
}

const DROP_POLYGON = dropPolygon();

function insidePolygon(polygon, x, y) {
  let inside = false;
  for (let i = 0, j = polygon.length - 1; i < polygon.length; j = i++) {
    const [xi, yi] = polygon[i];
    const [xj, yj] = polygon[j];
    if (yi > y !== yj > y && x < ((xj - xi) * (y - yi)) / (yj - yi) + xi) inside = !inside;
  }
  return inside;
}

function isMark(x, y) {
  const distance = Math.hypot(x - CENTRE, y - CENTRE);
  return (
    Math.abs(distance - RING_RADIUS) <= RING_WIDTH / 2 || insidePolygon(FUNNEL_POLYGON, x, y) || insidePolygon(DROP_POLYGON, x, y)
  );
}

function isDisc(x, y) {
  return Math.hypot(x - CENTRE, y - CENTRE) <= DISC_RADIUS;
}

function drawPixels(size, opaqueSquare) {
  const pixels = Buffer.alloc(size * size * RGBA_BYTES);
  const scale = VIEW_BOX / size;
  const sampleCount = SAMPLES_PER_AXIS * SAMPLES_PER_AXIS;
  for (let row = 0; row < size; row++) {
    for (let column = 0; column < size; column++) {
      let disc = 0;
      let mark = 0;
      for (let sy = 0; sy < SAMPLES_PER_AXIS; sy++) {
        for (let sx = 0; sx < SAMPLES_PER_AXIS; sx++) {
          const x = (column + (sx + PIXEL_CENTRE) / SAMPLES_PER_AXIS) * scale;
          const y = (row + (sy + PIXEL_CENTRE) / SAMPLES_PER_AXIS) * scale;
          if (opaqueSquare || isDisc(x, y)) disc++;
          if (isMark(x, y)) mark++;
        }
      }
      const offset = (row * size + column) * RGBA_BYTES;
      const markShare = disc === 0 ? 0 : mark / disc;
      for (let channel = 0; channel < BADGE_COLOUR.length; channel++) {
        pixels[offset + channel] = Math.round(BADGE_COLOUR[channel] + (MARK_COLOUR[channel] - BADGE_COLOUR[channel]) * markShare);
      }
      pixels[offset + 3] = Math.round((MAX_CHANNEL * disc) / sampleCount);
    }
  }
  return pixels;
}

function scanlines(pixels, size) {
  const rowBytes = size * RGBA_BYTES;
  const raw = Buffer.alloc((rowBytes + 1) * size);
  for (let row = 0; row < size; row++) pixels.copy(raw, row * (rowBytes + 1) + 1, row * rowBytes, (row + 1) * rowBytes);
  return raw;
}

function chunk(type, data) {
  const length = Buffer.alloc(UINT32_BYTES);
  length.writeUInt32BE(data.length);
  const body = Buffer.concat([Buffer.from(type, 'ascii'), data]);
  const checksum = Buffer.alloc(UINT32_BYTES);
  checksum.writeUInt32BE(crc32(body));
  return Buffer.concat([length, body, checksum]);
}

function encodePng(size, raw) {
  const header = Buffer.alloc(IHDR_BYTES);
  header.writeUInt32BE(size, 0);
  header.writeUInt32BE(size, IHDR_HEIGHT_OFFSET);
  header[IHDR_BIT_DEPTH_OFFSET] = PNG_BIT_DEPTH;
  header[IHDR_COLOUR_TYPE_OFFSET] = PNG_COLOUR_TYPE_RGBA;
  return Buffer.concat([
    PNG_SIGNATURE,
    chunk('IHDR', header),
    chunk('IDAT', deflateSync(raw, { level: DEFLATE_LEVEL })),
    chunk('IEND', Buffer.alloc(0)),
  ]);
}

function encodeIco(size, png) {
  const header = Buffer.alloc(ICO_DIRECTORY_BYTES);
  header.writeUInt16LE(ICO_TYPE_ICON, ICO_TYPE_OFFSET);
  header.writeUInt16LE(1, ICO_COUNT_OFFSET);
  header[ICO_WIDTH_OFFSET] = size;
  header[ICO_HEIGHT_OFFSET] = size;
  header.writeUInt16LE(1, ICO_PLANES_OFFSET);
  header.writeUInt16LE(ICO_BITS_PER_PIXEL, ICO_BIT_COUNT_OFFSET);
  header.writeUInt32LE(png.length, ICO_SIZE_OFFSET);
  header.writeUInt32LE(ICO_DIRECTORY_BYTES, ICO_IMAGE_OFFSET_OFFSET);
  return Buffer.concat([header, png]);
}

function decodedScanlines(png) {
  const parts = [];
  let offset = PNG_SIGNATURE.length;
  while (offset < png.length) {
    const length = png.readUInt32BE(offset);
    if (png.toString('ascii', offset + UINT32_BYTES, offset + CHUNK_DATA_OFFSET) === 'IDAT') {
      parts.push(png.subarray(offset + CHUNK_DATA_OFFSET, offset + CHUNK_DATA_OFFSET + length));
    }
    offset += length + CHUNK_OVERHEAD_BYTES;
  }
  return inflateSync(Buffer.concat(parts));
}

function svgText() {
  return [
    `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${VIEW_BOX} ${VIEW_BOX}">`,
    `  <circle cx="${CENTRE}" cy="${CENTRE}" r="${DISC_RADIUS}" fill="${BADGE_HEX}"/>`,
    `  <circle cx="${CENTRE}" cy="${CENTRE}" r="${RING_RADIUS}" fill="none" stroke="${MARK_HEX}" stroke-width="${RING_WIDTH}"/>`,
    `  <path fill="${MARK_HEX}" d="${FUNNEL_PATH}"/>`,
    `  <path fill="${MARK_HEX}" d="${DROP_PATH}"/>`,
    '</svg>',
    '',
  ].join('\n');
}

const faviconRaw = scanlines(drawPixels(FAVICON_SIZE, false), FAVICON_SIZE);
const touchIconRaw = scanlines(drawPixels(TOUCH_ICON_SIZE, true), TOUCH_ICON_SIZE);

if (process.argv.includes('--check')) {
  const problems = [];
  if (readFileSync(join(PUBLIC_FOLDER, FILE_SVG), 'utf8').replaceAll('\r\n', '\n') !== svgText()) problems.push(FILE_SVG);
  const ico = readFileSync(join(PUBLIC_FOLDER, FILE_ICO));
  if (!decodedScanlines(ico.subarray(ICO_DIRECTORY_BYTES)).equals(faviconRaw)) problems.push(FILE_ICO);
  if (!decodedScanlines(readFileSync(join(PUBLIC_FOLDER, FILE_TOUCH_ICON))).equals(touchIconRaw)) problems.push(FILE_TOUCH_ICON);
  if (problems.length > 0) {
    console.error(`Tab icons differ from the generator, run node scripts/generate-favicons.mjs: ${problems.join(', ')}`);
    process.exit(1);
  }
  console.log('tab icons match the generator');
} else {
  writeFileSync(join(PUBLIC_FOLDER, FILE_SVG), svgText());
  writeFileSync(join(PUBLIC_FOLDER, FILE_ICO), encodeIco(FAVICON_SIZE, encodePng(FAVICON_SIZE, faviconRaw)));
  writeFileSync(join(PUBLIC_FOLDER, FILE_TOUCH_ICON), encodePng(TOUCH_ICON_SIZE, touchIconRaw));
  console.log(`tab icons written to ${PUBLIC_FOLDER}`);
}
