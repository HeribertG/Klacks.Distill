// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { describe, expect, it } from 'vitest';
import { lines, listFiles, readBytes, readText } from './project-files';

const HEADER = '// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only';
const SUMMARY_START = '/**';
const BOM = [0xef, 0xbb, 0xbf];
const SUMMARY_FREE_SUFFIXES = ['.interface.ts', '.type.ts'];

const sourceFiles = listFiles('src', '.ts');
const headedFiles = [...sourceFiles, ...listFiles('scripts', '.mjs'), 'vitest.config.ts'];
const testFiles = listFiles('test', '.ts');

describe('file headers', () => {
  it('finds the source files', () => {
    expect(sourceFiles.length).toBeGreaterThan(0);
    expect(testFiles.length).toBeGreaterThan(0);
  });

  it.each([...headedFiles, ...testFiles])('%s starts with the licence line and has no byte order mark', (file) => {
    expect([...readBytes(file).subarray(0, BOM.length)]).not.toEqual(BOM);
    expect(lines(readText(file))[0]).toBe(HEADER);
  });

  it.each(headedFiles)('%s has an empty line after the licence line', (file) => {
    expect(lines(readText(file))[1]).toBe('');
  });

  it.each(headedFiles.filter((file) => !SUMMARY_FREE_SUFFIXES.some((suffix) => file.endsWith(suffix))))(
    '%s has an English summary block right after the licence line',
    (file) => {
      expect(lines(readText(file))[2]?.startsWith(SUMMARY_START)).toBe(true);
    },
  );
});
