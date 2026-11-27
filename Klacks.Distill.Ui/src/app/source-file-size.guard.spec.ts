// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { dirname, resolve } from 'path';
import { fileURLToPath } from 'url';
import { countLines, importsTestSupportFolder, isSizeScannedSource, scanFilesImportingTestSupport, scanLineCounts } from './testing/source-file-size.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const KNOWN_FILE = 'src/app/app.config.ts';
const FILE_LINE_LIMIT = 800;

describe('source file size', () => {
  const counts = scanLineCounts(UI_ROOT);

  describe('scanner', () => {
    it('counts lines like File.ReadAllLines: a trailing line break adds no line, CRLF and LF count the same', () => {
      expect(countLines('')).toBe(0);
      expect(countLines('a')).toBe(1);
      expect(countLines('a\n')).toBe(1);
      expect(countLines('a\nb')).toBe(2);
      expect(countLines('a\r\nb\r\n')).toBe(2);
      expect(countLines('a\n\n')).toBe(2);
    });

    it('scans production .ts and .html but leaves specs, declaration files and the testing folder out', () => {
      expect(isSizeScannedSource('src/app/domain/x.service.ts')).toBe(true);
      expect(isSizeScannedSource('src/app/presentation/x/x.component.html')).toBe(true);
      expect(isSizeScannedSource('src/app/domain/x.service.spec.ts')).toBe(false);
      expect(isSizeScannedSource('src/app/testing/x.testing.ts')).toBe(false);
      expect(isSizeScannedSource('src/typings.d.ts')).toBe(false);
      expect(isSizeScannedSource('src/app/x/styles.scss')).toBe(false);
      expect(isSizeScannedSource('src/assets/i18n/en.json')).toBe(false);
    });

    it('scans the app', () => {
      expect(Object.keys(counts)).toContain(KNOWN_FILE);
    });
  });

  describe('excluded test support', () => {
    it('detects imports of the testing folder', () => {
      expect(importsTestSupportFolder("import { a } from '../testing/time-zone.testing';")).toBe(true);
      expect(importsTestSupportFolder("import { a } from './testing/x';")).toBe(true);
      expect(importsTestSupportFolder("const m = await import('src/app/testing/x');")).toBe(true);
      expect(importsTestSupportFolder("import { a } from './layer-dependencies.guard';")).toBe(false);
    });

    it('is not imported by any scanned production file, so excluded files cannot hide production code', () => {
      const importers = scanFilesImportingTestSupport(UI_ROOT, Object.keys(counts));

      expect(importers, `Only specs may import src/app/testing (it is excluded from the size scan):\n${importers.join('\n')}`).toEqual([]);
    });
  });

  it('keeps every file within the limit', () => {
    const offenders = Object.entries(counts)
      .filter(([, lines]) => lines > FILE_LINE_LIMIT)
      .map(([file, lines]) => `  ${file}: ${lines} lines`);

    expect(offenders, `Files above ${FILE_LINE_LIMIT} lines (split the file, no exceptions):\n${offenders.join('\n')}`).toEqual([]);
  });
});
