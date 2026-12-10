// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard for the browser tab icons: index.html links favicon.ico (32 px), favicon.svg and apple-touch-icon.png (180 px) instead of
 * an empty data: icon, the files lie in public/, the build copies public/ to the root of the output, the SVG carries the funnel
 * and drop paths of the logo component, and the production build checks the files against scripts/generate-favicons.mjs.
 */
import { existsSync, readFileSync } from 'fs';
import { dirname, resolve } from 'path';
import { fileURLToPath } from 'url';

const UI_ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');
const PUBLIC_FOLDER = resolve(UI_ROOT, 'public');
const INDEX_FILE = resolve(UI_ROOT, 'src', 'index.html');
const ANGULAR_FILE = resolve(UI_ROOT, 'angular.json');
const PACKAGE_FILE = resolve(UI_ROOT, 'package.json');
const LOGO_COMPONENT_FILE = resolve(UI_ROOT, 'src', 'app', 'presentation', 'icons', 'icon-logo.component.ts');
const FAVICON_ICO = 'favicon.ico';
const FAVICON_SVG = 'favicon.svg';
const TOUCH_ICON = 'apple-touch-icon.png';
const FAVICON_SIZE = 32;
const TOUCH_ICON_SIZE = 180;
const PNG_WIDTH_OFFSET = 16;
const PNG_HEIGHT_OFFSET = 20;
const ICO_DIRECTORY_BYTES = 22;
const PNG_SIGNATURE = '\x89PNG';
const GENERATOR_CHECK = 'node scripts/generate-favicons.mjs --check';

interface AssetEntry {
  glob?: string;
  input?: string;
  output?: string;
}

function readLinks(html: string): { rel: string; href: string }[] {
  return [...html.matchAll(/<link\s+rel="([^"]+)"\s+href="([^"]+)"/g)].map((match) => ({ rel: match[1], href: match[2] }));
}

describe('favicon guard', () => {
  const html = readFileSync(INDEX_FILE, 'utf-8');

  it('links the three tab icons and no empty data: icon', () => {
    const links = readLinks(html);

    expect(html).not.toContain('href="data:');
    expect(links).toContainEqual({ rel: 'icon', href: FAVICON_ICO });
    expect(links).toContainEqual({ rel: 'icon', href: FAVICON_SVG });
    expect(links).toContainEqual({ rel: 'apple-touch-icon', href: TOUCH_ICON });
  });

  it('keeps every linked icon in public/, which the build copies to the root of the output', () => {
    const angular = JSON.parse(readFileSync(ANGULAR_FILE, 'utf-8'));
    const assets = angular.projects['distill-ui'].architect.build.options.assets as AssetEntry[];
    const iconHrefs = readLinks(html)
      .filter((link) => link.rel.includes('icon'))
      .map((link) => link.href);

    expect(assets).toContainEqual({ glob: '**/*', input: 'public' });
    for (const href of iconHrefs) {
      expect(existsSync(resolve(PUBLIC_FOLDER, href))).toBe(true);
    }
  });

  it('has a 32 px PNG inside the ICO and a 180 px apple touch icon', () => {
    const ico = readFileSync(resolve(PUBLIC_FOLDER, FAVICON_ICO));
    const embedded = ico.subarray(ICO_DIRECTORY_BYTES);
    const touchIcon = readFileSync(resolve(PUBLIC_FOLDER, TOUCH_ICON));

    expect(embedded.toString('latin1', 0, PNG_SIGNATURE.length)).toBe(PNG_SIGNATURE);
    expect(embedded.readUInt32BE(PNG_WIDTH_OFFSET)).toBe(FAVICON_SIZE);
    expect(embedded.readUInt32BE(PNG_HEIGHT_OFFSET)).toBe(FAVICON_SIZE);
    expect(touchIcon.readUInt32BE(PNG_WIDTH_OFFSET)).toBe(TOUCH_ICON_SIZE);
    expect(touchIcon.readUInt32BE(PNG_HEIGHT_OFFSET)).toBe(TOUCH_ICON_SIZE);
  });

  it('draws the SVG icon with the paths of the logo component', () => {
    const svg = readFileSync(resolve(PUBLIC_FOLDER, FAVICON_SVG), 'utf-8');
    const logoPaths = [...readFileSync(LOGO_COMPONENT_FILE, 'utf-8').matchAll(/\sd="([^"]+)"/g)].map((match) => match[1]);

    expect(logoPaths.length).toBeGreaterThan(0);
    for (const path of logoPaths) {
      expect(svg).toContain(`d="${path}"`);
    }
  });

  it('checks the icons against their generator in the production build', () => {
    const scripts = JSON.parse(readFileSync(PACKAGE_FILE, 'utf-8')).scripts as Record<string, string>;

    expect(scripts['build']).toContain(GENERATOR_CHECK);
  });
});
