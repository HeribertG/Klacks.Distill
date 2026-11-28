// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { remoteLogoutOf } from './remote-logout.helper';

describe('remoteLogoutOf', () => {
  it('reads a missing header as "none", the case of mail and Slack and of a first sign-in', () => {
    expect(remoteLogoutOf(null)).toBe('none');
  });

  it('reads "done" as done', () => {
    expect(remoteLogoutOf('done')).toBe('done');
    expect(remoteLogoutOf(' done ')).toBe('done');
  });

  it.each(['failed', 'Done', '', 'yes', 'done, failed'])('reads %j as failed, so the user is told to look under Devices', (value) => {
    expect(remoteLogoutOf(value)).toBe('failed');
  });
});
