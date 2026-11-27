// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'fs';
import { tmpdir } from 'os';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import {
  ALLOWED_TARGETS,
  findViolations,
  isProductionSource,
  layerOf,
  packageImports,
  productionFiles,
  relativeImports,
} from './testing/layer-dependencies.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const KNOWN_FILE = 'src/app/domain/constants/app-paths.constants.ts';
const RULE =
  'Layers: presentation -> application, domain; application -> infrastructure, domain; infrastructure -> domain; ' +
  'domain -> nothing (no Angular package either). Presentation never imports infrastructure: move the call into the page ' +
  'service of the feature.';

const writeFixture = (root: string, files: Readonly<Record<string, string>>): void => {
  for (const [path, content] of Object.entries(files)) {
    mkdirSync(dirname(join(root, path)), { recursive: true });
    writeFileSync(join(root, path), content, 'utf8');
  }
};

describe('layer dependencies', () => {
  describe('scanner', () => {
    it('names the layer by the first folder below src/app, also for the layer folder itself, and leaves the composition root out', () => {
      expect(layerOf('src/app/presentation/workplace/notes/notes.component.ts')).toBe('presentation');
      expect(layerOf('src/app/infrastructure/api/data-notes.service.ts')).toBe('infrastructure');
      expect(layerOf('src/app/infrastructure')).toBe('infrastructure');
      expect(layerOf('src/app/app.config.ts')).toBeNull();
      expect(layerOf('src/app')).toBeNull();
      expect(layerOf('src/app/testing/x.testing.ts')).toBeNull();
    });

    it('finds static, re-exported, type-only and dynamic relative imports, and the package imports apart', () => {
      const source = [
        "import { A } from '../../infrastructure/api/a';",
        "export { B } from './b';",
        "import type { C } from '../c';",
        "const d = await import('../../d');",
        "import { Component } from '@angular/core';",
      ].join('\n');
      expect(relativeImports(source)).toEqual(['../../infrastructure/api/a', './b', '../c', '../../d']);
      expect(packageImports(source)).toEqual(['@angular/core']);
    });

    it('forbids presentation -> infrastructure and every edge into presentation', () => {
      expect(ALLOWED_TARGETS.presentation).not.toContain('infrastructure');
      expect(ALLOWED_TARGETS.application).not.toContain('presentation');
      expect(ALLOWED_TARGETS.domain).toEqual(['domain']);
      expect(isProductionSource('src/app/x.component.spec.ts')).toBe(false);
    });

    it('scans the app', () => {
      expect(productionFiles(UI_ROOT)).toContain(KNOWN_FILE);
    });

    it('reports a forbidden import of a file, of a layer folder (barrel) and an Angular import in the domain', () => {
      const root = mkdtempSync(join(tmpdir(), 'distill-layer-guard-'));
      try {
        writeFixture(root, {
          'src/app/presentation/page/page.component.ts': [
            "import { A } from '../../infrastructure/api/a.service';",
            "import { B } from '../../infrastructure';",
            "import { C } from '../../application/c.service';",
          ].join('\n'),
          'src/app/domain/helpers/d.helper.ts': "import { HttpErrorResponse } from '@angular/common/http';",
          'src/app/infrastructure/api/a.service.ts': 'export class A {}',
          'src/app/infrastructure/index.ts': "export * from './api/a.service';",
          'src/app/application/c.service.ts': 'export class C {}',
        });

        expect(findViolations(root)).toEqual([
          'src/app/domain/helpers/d.helper.ts -> @angular/common/http (domain may not import Angular)',
          'src/app/presentation/page/page.component.ts -> src/app/infrastructure (presentation may not import infrastructure)',
          'src/app/presentation/page/page.component.ts -> src/app/infrastructure/api/a.service (presentation may not import infrastructure)',
        ]);
      } finally {
        rmSync(root, { recursive: true, force: true });
      }
    });
  });

  it('has no forbidden import', () => {
    const violations = findViolations(UI_ROOT);
    expect(violations, `${RULE}\n${violations.join('\n')}`).toEqual([]);
  });
});
