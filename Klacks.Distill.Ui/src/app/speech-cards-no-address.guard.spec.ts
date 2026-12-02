// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readdirSync, readFileSync } from 'fs';
import { dirname, join } from 'path';
import { fileURLToPath } from 'url';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const SPEECH_CARDS = join(APP_ROOT, 'presentation', 'workplace', 'speech');
const TEMPLATE_EXTENSION = '.component.html';
const FORBIDDEN: readonly (readonly [string, RegExp])[] = [
  ['an address field', /type\s*=\s*["']url["']/i],
  ['a password or key field', /type\s*=\s*["']password["']|<app-password-input\b/i],
  ['an address or key id', /id\s*=\s*["'][^"']*(?:address|url|key)[^"']*["']/i],
  ['a form with a save button', /<form\b|type\s*=\s*["']submit["']/i],
];
const RULE =
  'The speech cards never ask for the address of Klacks.Stt or a key: Distill knows the address itself (the start script hands ' +
  'it to the API) and every change saves itself, so there is no form and no save button.';

describe('the speech cards ask for no address and no key', () => {
  const templates = readdirSync(SPEECH_CARDS).filter((name) => name.endsWith(TEMPLATE_EXTENSION));

  it('scans the speech settings card and the voice card', () => {
    expect(templates).toEqual(expect.arrayContaining(['speech-settings-card.component.html', 'speech-voice-card.component.html']));
  });

  it.each(FORBIDDEN)('no template has %s', (_name, pattern) => {
    const offenders = templates.filter((name) => pattern.test(readFileSync(join(SPEECH_CARDS, name), 'utf8')));

    expect({ offenders, rule: RULE }).toEqual({ offenders: [], rule: RULE });
  });
});
