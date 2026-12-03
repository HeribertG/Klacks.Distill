// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ownerNotificationSaveErrorKey } from './owner-notification-save-error-key.helper';

const refusal = (field: string): unknown => ({ errors: { [field]: ['x'] } });

describe('ownerNotificationSaveErrorKey', () => {
  it.each([
    ['Language', 'notifications.error.language'],
    ['$.linkBaseUrl', 'notifications.error.link'],
    ['LinkBaseUrl', 'notifications.error.link'],
    ['BotToken', 'notifications.error.token'],
    ['Other', 'notifications.error.invalid'],
  ])('names the field %s of a 400', (field, key) => {
    expect(ownerNotificationSaveErrorKey(400, refusal(field))).toBe(key);
  });

  it('maps the other statuses and gives nothing for 401', () => {
    expect(ownerNotificationSaveErrorKey(401, null)).toBeNull();
    expect(ownerNotificationSaveErrorKey(424, { code: 'BotUnreachable' })).toBe('notifications.error.bot-unreachable');
    expect(ownerNotificationSaveErrorKey(413, null)).toBe('notifications.error.too-large');
    expect(ownerNotificationSaveErrorKey(0, null)).toBe('errors.unreachable');
    expect(ownerNotificationSaveErrorKey(500, null)).toBe('errors.generic');
  });
});
