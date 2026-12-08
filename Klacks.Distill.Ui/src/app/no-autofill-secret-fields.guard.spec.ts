// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join, relative } from 'path';
import { fileURLToPath } from 'url';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './testing/source-files.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const TEMPLATE_EXTENSION = '.html';
const toPosix = (value: string): string => value.split('\\').join('/');
const PASSWORD_INPUT_TEMPLATE = 'presentation/shared/password-input/password-input.component.html';
const SIGN_IN_FORMS: readonly string[] = [
  'presentation/auth/login/login.component.html',
  'presentation/auth/setup/setup.component.html',
  'presentation/shared/step-up-dialog/step-up-dialog.component.html',
  'presentation/workplace/profile/change-password-dialog/change-password-dialog.component.html',
];
const EXEMPT_TEMPLATES: readonly string[] = [...SIGN_IN_FORMS, PASSWORD_INPUT_TEMPLATE];
const TAGS = /<(input|app-password-input)\b[^>]*>/gis;
const RAW_PASSWORD_FIELD = /\btype\s*=\s*["']password["']|\[type\]\s*=/i;
const NO_AUTOFILL = /\bappNoAutofill\b/;
const PASSWORD_MANAGER_OPT_OUT = /\[passwordManagerOptOut\]\s*=\s*["']true["']/;
const RULE =
  'Every secret field that is not the Distill sign-in, setup or password change (an API key, a token, a mailbox password) must keep ' +
  'password managers away: a raw type="password" input (or one whose [type] is bound, it may turn into a password) carries appNoAutofill, an <app-password-input> sets [passwordManagerOptOut]="true". ' +
  'Do not add the field to the sign-in list unless it really is the Distill password.';

const templates = (): string[] =>
  collectFiles(APP_ROOT, (path) => path.endsWith(TEMPLATE_EXTENSION), BUILD_OUTPUT_FOLDERS).map((path) =>
    toPosix(relative(APP_ROOT, path)),
  );

function offendersIn(source: string): string[] {
  return Array.from(source.matchAll(TAGS))
    .filter(([tag, name]) =>
      name.toLowerCase() === 'input' ? RAW_PASSWORD_FIELD.test(tag) && !NO_AUTOFILL.test(tag) : !PASSWORD_MANAGER_OPT_OUT.test(tag),
    )
    .map(([tag]) => tag.replace(/\s+/g, ' '));
}

describe('secret fields outside the sign-in keep password managers away', () => {
  describe('rule', () => {
    it('flags a raw password input without the directive and a password input component without the opt-out', () => {
      expect(offendersIn('<input type="password" id="a" />')).toHaveLength(1);
      expect(offendersIn('<input [type]="kind()" />')).toHaveLength(1);
      expect(offendersIn('<app-password-input inputId="a" />')).toHaveLength(1);
    });

    it('accepts the marked forms and ignores other inputs', () => {
      expect(offendersIn('<input\n type="password" appNoAutofill />')).toEqual([]);
      expect(offendersIn('<input [type]="kind()" appNoAutofill />')).toEqual([]);
      expect(offendersIn('<app-password-input [passwordManagerOptOut]="true" />')).toEqual([]);
      expect(offendersIn('<input type="text" id="a" />')).toEqual([]);
    });
  });

  it('knows the templates that are exempt: the sign-in forms and the shared password input with its own switch', () => {
    const found = templates();
    for (const form of EXEMPT_TEMPLATES) expect(found).toContain(form);
  });

  it('marks every secret field that is not a sign-in form', () => {
    const offenders = templates()
      .filter((path) => !EXEMPT_TEMPLATES.includes(path))
      .flatMap((path) => offendersIn(readFileSync(join(APP_ROOT, path), 'utf8')).map((tag) => `${path}: ${tag}`));

    expect({ offenders, rule: RULE }).toEqual({ offenders: [], rule: RULE });
  });
});
