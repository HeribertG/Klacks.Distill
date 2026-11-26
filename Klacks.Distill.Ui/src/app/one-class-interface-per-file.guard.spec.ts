// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { dirname, resolve } from 'path';
import { fileURLToPath } from 'url';
import { isScannedSource, scanDeclarationCounts, topLevelClassAndInterfaceNames } from './testing/one-class-interface-per-file.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const KNOWN_FILE = 'src/app/app.config.ts';
const MAX_DECLARATIONS_PER_FILE = 1;
const RULE =
  'Every class and every interface lives in its own file (Klacks.Distill.Ui rule, copied from Klacks.Ui). ' +
  'Function helpers (*.helper.ts) and constants files may export several ' +
  'functions or constants, but at most one class or interface. Move the extra declaration into a file next to it ' +
  '({name}.interface.ts, {name}.component.ts, {entity}.model.ts, ...) and update the importers.';

describe('one class or interface per file', () => {
  const { files, counts } = scanDeclarationCounts(UI_ROOT);

  describe('scanner', () => {
    it('counts top-level classes and interfaces, exported or not, but no type aliases, enums or nested types', () => {
      const source = [
        'export interface IA { b: { c: string } }',
        'interface IHidden {}',
        'export abstract class A {}',
        'declare class Ambient {}',
        'export default class {}',
        'export type T = string;',
        'export enum E { X }',
        'export function f(): void { class Local {} }',
        "declare module 'x' { interface IAugmented {} }",
      ].join('\n');

      const names = topLevelClassAndInterfaceNames('sample.ts', source);

      expect(names).toEqual(['IA', 'IHidden', 'A', 'Ambient', '<default class>']);
    });

    it('leaves specs, declaration files and test support files out of the scan', () => {
      expect(isScannedSource('src/app/domain/x.service.spec.ts')).toBe(false);
      expect(isScannedSource('src/app/shared/testing/time-zone.testing.ts')).toBe(false);
      expect(isScannedSource('src/app/testing/mock.ts')).toBe(false);
      expect(isScannedSource('src/typings.d.ts')).toBe(false);
      expect(isScannedSource('src/app/infrastructure/api/x.service.ts')).toBe(true);
    });

    it('scans the app', () => {
      expect(files).toContain(KNOWN_FILE);
    });
  });

  it('declares at most one class or interface per file', () => {
    const offending = Object.entries(counts)
      .filter(([, names]) => names.length > MAX_DECLARATIONS_PER_FILE)
      .map(([file, names]) => `  ${file} -> ${names.join(', ')}`);

    expect(offending, `${RULE}\n${offending.join('\n')}`).toEqual([]);
  });
});
