// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Import scanner behind the layer guard: resolves every relative import of a production file under src/app and names the
 * layer of the importing and of the imported file (an import of a layer folder itself, such as '../../infrastructure',
 * counts as that layer). Files directly in src/app (app.config.ts, app.routes.ts, app.component.ts) are the composition
 * root and belong to no layer. The domain layer depends on nothing: it may not import Angular packages either.
 * @param uiRoot - Absolute path of the Klacks.Distill.Ui project root (or of a fixture with the same layout)
 */
import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import * as ts from 'typescript';
import { collectFiles } from './source-files.testing';

export type Layer = 'domain' | 'infrastructure' | 'application' | 'presentation';

export const ALLOWED_TARGETS: Readonly<Record<Layer, readonly Layer[]>> = {
  domain: ['domain'],
  infrastructure: ['domain', 'infrastructure'],
  application: ['domain', 'infrastructure', 'application'],
  presentation: ['domain', 'application', 'presentation'],
};

export const FORBIDDEN_DOMAIN_PACKAGE_PREFIX = '@angular/';

const LAYERS: readonly Layer[] = ['domain', 'infrastructure', 'application', 'presentation'];
const APP_FOLDER = 'src/app';
const MIN_LAYER_PATH_PARTS = 3;
const SKIPPED_FOLDERS: readonly string[] = ['node_modules', 'dist', '.angular', 'testing'];

const toPosix = (value: string): string => value.split('\\').join('/');

export function layerOf(relativePath: string): Layer | null {
  const parts = toPosix(relativePath).split('/');
  if (parts[0] !== 'src' || parts[1] !== 'app' || parts.length < MIN_LAYER_PATH_PARTS) return null;
  return LAYERS.find((layer) => layer === parts[2]) ?? null;
}

export function isProductionSource(relativePath: string): boolean {
  const path = toPosix(relativePath);
  return path.endsWith('.ts') && !path.endsWith('.spec.ts') && !path.endsWith('.testing.ts') && !path.endsWith('.d.ts');
}

const importedNames = (source: string): string[] => ts.preProcessFile(source, true, true).importedFiles.map((file) => file.fileName);

export function relativeImports(source: string): string[] {
  return importedNames(source).filter((name) => name.startsWith('.'));
}

export function packageImports(source: string): string[] {
  return importedNames(source).filter((name) => !name.startsWith('.'));
}

export function productionFiles(uiRoot: string): string[] {
  return collectFiles(join(uiRoot, APP_FOLDER), (path) => isProductionSource(relative(uiRoot, path)), SKIPPED_FOLDERS).map((file) =>
    toPosix(relative(uiRoot, file)),
  );
}

export function findViolations(uiRoot: string): string[] {
  const violations: string[] = [];
  for (const from of productionFiles(uiRoot)) {
    const fromLayer = layerOf(from);
    if (fromLayer === null) continue;
    const source = readFileSync(join(uiRoot, from), 'utf8');
    for (const specifier of relativeImports(source)) {
      const target = toPosix(relative(uiRoot, resolve(uiRoot, dirname(from), specifier)));
      const targetLayer = layerOf(target);
      if (targetLayer !== null && !ALLOWED_TARGETS[fromLayer].includes(targetLayer)) {
        violations.push(`${from} -> ${target} (${fromLayer} may not import ${targetLayer})`);
      }
    }
    if (fromLayer === 'domain') {
      for (const name of packageImports(source).filter((pkg) => pkg.startsWith(FORBIDDEN_DOMAIN_PACKAGE_PREFIX))) {
        violations.push(`${from} -> ${name} (domain may not import Angular)`);
      }
    }
  }
  return violations.sort();
}
