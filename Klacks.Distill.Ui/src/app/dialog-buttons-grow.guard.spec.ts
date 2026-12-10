// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard for the dialog buttons: a footer button grows with its text (more languages will come), so the shared modal buttons and
 * every stylesheet that styles them set a minimum width and height, never a fixed width or height.
 */
import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './testing/source-files.testing';

const UI_ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');
const MODAL_BUTTONS = join(UI_ROOT, 'src', 'assets', 'standard-styles', 'modal-buttons.scss');
const STYLESHEET_EXTENSION = '.scss';
const FIXED_SIZE = /^[ \t]*(?:width|height)[ \t]*:/m;
const BUTTON_RULE = /\.(?:save-btn|save-btn-ok|new-btn|delete-btn|edit-btn|normal-btn)\b[^{};]*\{([^{}]*)\}/g;
const RULE =
  'Dialog buttons grow with their text: use min-width and min-height, never a fixed width or height ' +
  '(see src/assets/standard-styles/modal-buttons.scss).';

const fixedButtonRules = (source: string): string[] =>
  [...source.matchAll(BUTTON_RULE)].filter((match) => FIXED_SIZE.test(match[1])).map((match) => match[0].split('{')[0].trim());

describe('dialog buttons grow with their text', () => {
  it('gives the shared modal buttons a minimum size only', () => {
    const source = readFileSync(MODAL_BUTTONS, 'utf8');

    expect(FIXED_SIZE.test(source), RULE).toBe(false);
    expect(source).toContain('min-width: 180px');
    expect(source).toContain('min-height: 40px');
  });

  it('lets no stylesheet fix the width or height of a modal button', () => {
    const offenders = collectFiles(join(UI_ROOT, 'src'), (path) => path.endsWith(STYLESHEET_EXTENSION), BUILD_OUTPUT_FOLDERS)
      .flatMap((path) => fixedButtonRules(readFileSync(path, 'utf8')).map((rule) => `${relative(UI_ROOT, path)}: ${rule}`));

    expect(offenders, RULE).toEqual([]);
  });

  it('recognises a fixed size on a modal button and lets a minimum pass', () => {
    expect(fixedButtonRules('.save-btn {\n  width: 180px;\n}')).toEqual(['.save-btn']);
    expect(fixedButtonRules('.x .delete-btn {\n  height: 40px;\n}')).toEqual(['.x .delete-btn']);
    expect(fixedButtonRules('.save-btn {\n  min-width: 180px;\n  min-height: 40px;\n}')).toEqual([]);
  });
});
