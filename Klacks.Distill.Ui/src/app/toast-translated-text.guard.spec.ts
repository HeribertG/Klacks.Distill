// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './testing/source-files.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const toPosix = (value: string): string => value.split('\\').join('/');
const KNOWN_FILE = 'src/app/app.config.ts';
const SCANNED_ROOTS: readonly string[] = ['src'];
const TYPESCRIPT_EXTENSION = '.ts';
const SPEC_SUFFIX = '.spec.ts';
const QUOTED_TEXT_TOAST_CALL = /\b\w*toast\w*\s*\.\s*show\w+\(\s*['"]/i;
const BACKTICK_KEY_OR_EMPTY_TOAST_CALL = /\b\w*toast\w*\s*\.\s*show\w+\(\s*`(?:[a-z0-9_-]+(?:\.[a-z0-9_-]+)+)?`/i;
const RULE =
  'ToastService.showSuccess(text) and showError(text) show their text verbatim, they do not translate. Pass ' +
  "this.translate.instant('<key>'). A string literal as toast text is a raw i18n key, untranslated English or an empty toast.";

const collectProductionFiles = (directory: string): string[] =>
  collectFiles(
    directory,
    (path) => path.endsWith(TYPESCRIPT_EXTENSION) && !path.endsWith(SPEC_SUFFIX),
    BUILD_OUTPUT_FOLDERS,
  );

const hasUntranslatedToastText = (source: string): boolean =>
  QUOTED_TEXT_TOAST_CALL.test(source) || BACKTICK_KEY_OR_EMPTY_TOAST_CALL.test(source);

describe('toast text is translated', () => {
  const files = SCANNED_ROOTS.flatMap((root) => collectProductionFiles(join(UI_ROOT, root)));

  describe('rule', () => {
    it('flags an i18n key passed directly to a toast service, also across line breaks', () => {
      expect(hasUntranslatedToastText("this.toastService.showError('setting.branches.error.save');")).toBe(true);
      expect(hasUntranslatedToastText("this.toastShowService.showSuccess(\n  'floor-plan.save.success', 'x');")).toBe(true);
      expect(hasUntranslatedToastText('this.toast.showInfo(`a.b`);')).toBe(true);
    });

    it('flags an empty toast text', () => {
      expect(hasUntranslatedToastText("this.toastService.showError('', 'login.oauth2.error');")).toBe(true);
      expect(hasUntranslatedToastText('this.toastService.showInfo(\n  "", "auth.forgot-password.success");')).toBe(true);
      expect(hasUntranslatedToastText('this.toastService.showInfo(``);')).toBe(true);
    });

    it('flags hard-coded text, also when concatenated', () => {
      expect(hasUntranslatedToastText("this.toastShowService.showError('Empty response body');")).toBe(true);
      expect(hasUntranslatedToastText("this.toastShowService.showError(\n  'Validation error for ' + key, messages);")).toBe(true);
    });

    it('accepts translated text, composed translations, constants and non-toast wrappers', () => {
      expect(hasUntranslatedToastText("this.toastService.showError(this.translate.instant('setting.branches.error.save'));")).toBe(false);
      expect(hasUntranslatedToastText("this.toastService.showError(this.translate.instant(KEY), 'login.oauth2.error');")).toBe(false);
      expect(hasUntranslatedToastText('this.toast.showError(`${this.translate.instant(KEY)}: ${names}`, NAME);')).toBe(false);
      expect(hasUntranslatedToastText('this.toastService.showError(SAVE_ERROR_MESSAGE);')).toBe(false);
      expect(hasUntranslatedToastText("this.showError('setting.report.error.load');")).toBe(false);
    });
  });

  it('scans the app', () => {
    expect(files.map((file) => toPosix(relative(UI_ROOT, file)))).toContain(KNOWN_FILE);
  });

  it('never passes a string literal as toast text', () => {
    const offenders = files
      .map((file) => toPosix(relative(UI_ROOT, file)))
      .filter((file) => hasUntranslatedToastText(readFileSync(join(UI_ROOT, file), 'utf8')))
      .sort();

    expect(offenders, `${RULE}\n${offenders.join('\n')}`).toEqual([]);
  });
});
