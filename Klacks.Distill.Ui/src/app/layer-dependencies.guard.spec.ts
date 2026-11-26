// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { dirname, resolve } from 'path';
import { fileURLToPath } from 'url';
import { ALLOWED_TARGETS, findViolations, isProductionSource, layerOf, relativeImports } from './testing/layer-dependencies.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const RULE =
  'Layers: presentation -> application, domain; application -> infrastructure, domain; infrastructure -> domain; ' +
  'domain -> nothing. Presentation never imports infrastructure: move the call into the page service of the feature.';

describe('layer dependencies', () => {
  describe('scanner', () => {
    it('names the layer by the first folder below src/app and leaves the composition root out', () => {
      expect(layerOf('src/app/presentation/workplace/notes/notes.component.ts')).toBe('presentation');
      expect(layerOf('src/app/infrastructure/api/data-notes.service.ts')).toBe('infrastructure');
      expect(layerOf('src/app/app.config.ts')).toBeNull();
      expect(layerOf('src/app/testing/x.testing.ts')).toBeNull();
    });

    it('finds static, re-exported, type-only and dynamic relative imports, not package imports', () => {
      const source = [
        "import { A } from '../../infrastructure/api/a';",
        "export { B } from './b';",
        "import type { C } from '../c';",
        "const d = await import('../../d');",
        "import { Component } from '@angular/core';",
      ].join('\n');
      expect(relativeImports(source)).toEqual(['../../infrastructure/api/a', './b', '../c', '../../d']);
    });

    it('forbids presentation -> infrastructure and every edge into presentation', () => {
      expect(ALLOWED_TARGETS.presentation).not.toContain('infrastructure');
      expect(ALLOWED_TARGETS.application).not.toContain('presentation');
      expect(ALLOWED_TARGETS.domain).toEqual(['domain']);
      expect(isProductionSource('src/app/x.component.spec.ts')).toBe(false);
    });
  });

  it('has no forbidden import', () => {
    const violations = findViolations(UI_ROOT);
    expect(violations, `${RULE}\n${violations.join('\n')}`).toEqual([]);
  });
});
