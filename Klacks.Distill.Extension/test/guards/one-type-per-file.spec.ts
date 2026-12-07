// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { describe, expect, it } from 'vitest';
import { lines, listFiles, readText } from './project-files';

const TYPE_DECLARATION = /^(?:export\s+)?(?:declare\s+)?(?:abstract\s+)?(class|interface|enum|type)\s+([A-Za-z0-9_]+)(?:\s*<[^=]*>)?\s*(?:=|\{|extends|implements|$)/;
const INTERFACE_SUFFIX = '.interface.ts';
const TYPE_SUFFIX = '.type.ts';

function declarations(file: string): { kind: string; name: string }[] {
  return lines(readText(file))
    .map((line) => line.match(TYPE_DECLARATION))
    .filter((match): match is RegExpMatchArray => match !== null)
    .map((match) => ({ kind: match[1] ?? '', name: match[2] ?? '' }));
}

function kebab(name: string): string {
  return name.replace(/([a-z0-9])([A-Z])/g, '$1-$2').toLowerCase();
}

function baseName(file: string): string {
  return file.slice(file.lastIndexOf('/') + 1);
}

describe('one type per file', () => {
  const files = listFiles('src', '.ts');

  it.each(files)('%s declares at most one top-level type, in a file named after it', (file) => {
    const found = declarations(file);
    expect(found.length).toBeLessThanOrEqual(1);
    const [declaration] = found;
    if (declaration === undefined) {
      expect(file.endsWith(INTERFACE_SUFFIX) || file.endsWith(TYPE_SUFFIX)).toBe(false);
      return;
    }
    const expectedName = {
      interface: `${kebab(declaration.name)}${INTERFACE_SUFFIX}`,
      type: `${kebab(declaration.name)}${TYPE_SUFFIX}`,
      enum: `${kebab(declaration.name)}.enum.ts`,
      class: `${kebab(declaration.name)}.ts`,
    }[declaration.kind];
    expect(baseName(file)).toBe(expectedName);
  });

  it('recognises the declaration forms it guards', () => {
    expect(TYPE_DECLARATION.test('export interface KdfParameters {')).toBe(true);
    expect(TYPE_DECLARATION.test("export type FillOutcome = 'filled' | 'refused';")).toBe(true);
    expect(TYPE_DECLARATION.test('export type FillDecision =')).toBe(true);
    expect(TYPE_DECLARATION.test('export class VaultCryptoError extends Error {')).toBe(true);
    expect(TYPE_DECLARATION.test('class Hidden {')).toBe(true);
    expect(TYPE_DECLARATION.test('type Local<T> = T | null;')).toBe(true);
    expect(TYPE_DECLARATION.test("  type: 'module',")).toBe(false);
    expect(TYPE_DECLARATION.test('export const type = 1;')).toBe(false);
    expect(TYPE_DECLARATION.test("import type { FillOutcome } from './fill-outcome.type.js';")).toBe(false);
    expect(kebab('VaultCryptoErrorCode')).toBe('vault-crypto-error-code');
  });
});
