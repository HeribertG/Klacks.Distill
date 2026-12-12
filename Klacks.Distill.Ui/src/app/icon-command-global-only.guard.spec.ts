// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard: the look of an icon command (a button with the directive appIconCommand) comes from the global stylesheet only. A component
 * stylesheet that includes or defines a mixin for that look (instead of the global rule) is the way a new icon command once appeared as the bare browser button.
 */
import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './testing/source-files.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const GLOBAL_STYLESHEET = 'src/styles.scss';
const ICON_COMMAND_PARTIAL = 'src/assets/standard-styles/standard-icon-command.scss';
const SCANNED_ROOTS: readonly string[] = ['src'];
const STYLESHEET_EXTENSION = '.scss';
const BASE_LOOK_LINE = /^[ \t]*@(?:mixin|include)\s+(?:[\w-]+\.)?icon-command(?![\w-])/m;
const GLOBAL_RULE_LINE = /^\.icon-command\s*\{/m;
const PARTIAL_USE = /@(use|forward|import)\s+["'](?:[^"']*\/)?standard-icon-command(\.scss)?["']/;
const RULE =
  'The base look of .icon-command lives in src/assets/standard-styles/standard-icon-command.scss and is loaded once by ' +
  'src/styles.scss. A component stylesheet must not include or define a mixin for it; it may only override what is special to it ' +
  '(size, margin) in its own .icon-command rule.';

const toPosix = (value: string): string => value.split('\\').join('/');

const collectStylesheets = (directory: string): string[] =>
  collectFiles(directory, (path) => path.endsWith(STYLESHEET_EXTENSION), BUILD_OUTPUT_FOLDERS).map((path) =>
    toPosix(relative(UI_ROOT, path)),
  );

describe('the look of an icon command is emitted by the global stylesheet only', () => {
  const stylesheets = SCANNED_ROOTS.flatMap((root) => collectStylesheets(join(UI_ROOT, root)));
  const source = (file: string): string => readFileSync(join(UI_ROOT, file), 'utf8');

  it('scans the global stylesheet and the icon command partial, which holds the one global rule', () => {
    expect(stylesheets).toContain(GLOBAL_STYLESHEET);
    expect(stylesheets).toContain(ICON_COMMAND_PARTIAL);
    expect(GLOBAL_RULE_LINE.test(source(ICON_COMMAND_PARTIAL)), RULE).toBe(true);
  });

  it('loads the partial from src/styles.scss and from nowhere else', () => {
    const users = stylesheets.filter((file) => PARTIAL_USE.test(source(file)));

    expect(users, RULE).toEqual([GLOBAL_STYLESHEET]);
  });

  it('keeps every mixin or include of an icon command look out of all stylesheets', () => {
    const offenders = stylesheets.filter((file) => BASE_LOOK_LINE.test(source(file)));

    expect(offenders, RULE).toEqual([]);
  });

  it('recognises the includes and loads it guards against', () => {
    expect(BASE_LOOK_LINE.test('.icon-command {\n  @include page.icon-command;\n}')).toBe(true);
    expect(BASE_LOOK_LINE.test('@mixin icon-command {\n}')).toBe(true);
    expect(BASE_LOOK_LINE.test('  @include icon-command;')).toBe(true);
    expect(BASE_LOOK_LINE.test('.icon-command {\n  width: 28px;\n}')).toBe(false);
    expect(BASE_LOOK_LINE.test('@include icon-command-row;')).toBe(false);
    expect(PARTIAL_USE.test('@use "assets/standard-styles/standard-icon-command.scss";')).toBe(true);
    expect(PARTIAL_USE.test('@use "assets/standard-styles/standard-button.scss";')).toBe(false);
  });
});
