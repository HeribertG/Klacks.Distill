// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { discourseForumErrorKey } from './discourse-forum.helper';

describe('discourseForumErrorKey', () => {
  it.each(['forum.example', 'Forum.Example', '  meta.discourse.org  ', 'https://forum.example', 'https://forum.example/'])('accepts %j', (text) => {
    expect(discourseForumErrorKey(text)).toBeNull();
  });

  it.each([
    ['', 'empty'],
    ['   ', 'empty'],
    ['http://forum.example', 'scheme'],
    ['javascript:alert(1)', 'scheme'],
    ['forum.example:8443', 'port'],
    ['https://forum.example/forum', 'extra'],
    ['https://anna@forum.example', 'extra'],
    ['192.168.1.10', 'ip'],
    ['[::1]', 'ip'],
    ['localhost', 'single-label'],
    ['forum.local', 'reserved'],
    ['forum .example', 'invalid'],
    [`${'a'.repeat(301)}.example`, 'invalid'],
  ])('names the problem of %j with the forum sentence "%s"', (text, name) => {
    expect(discourseForumErrorKey(text)).toBe(`discourse-add.error.forum-${name}`);
  });
});
