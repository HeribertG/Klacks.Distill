// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { misskeyServerErrorKey } from './misskey-server.helper';

describe('misskeyServerErrorKey', () => {
  it.each([
    ['misskey.example', null],
    ['https://misskey.example/', null],
    ['', 'misskey-add.error.server-empty'],
    ['misskey.example/sub', 'misskey-add.error.server-extra'],
    ['misskey.example:443', 'misskey-add.error.server-port'],
    ['192.168.0.1', 'misskey-add.error.server-ip'],
    ['misskey', 'misskey-add.error.server-single-label'],
    ['misskey.local', 'misskey-add.error.server-reserved'],
    ['http://misskey.example', 'misskey-add.error.server-scheme'],
  ])('judges %j as %s with the server sentences', (text, key) => {
    expect(misskeyServerErrorKey(text)).toBe(key);
  });
});
