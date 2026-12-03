// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { LinkStatus } from '../models/linked-devices/link-status.interface';
import { isStartedLink, linkRefusalKindOf, linkStepOf } from './linked-device-answer.helper';

const status = (overrides: Partial<LinkStatus> = {}): LinkStatus => ({
  phase: 'Step',
  display: 'Qr',
  data: 'qr-data',
  expiresUtc: '2026-12-03T10:00:20Z',
  accountId: null,
  renewed: false,
  reason: null,
  ...overrides,
});

describe('linkStepOf', () => {
  it('hands on the QR string or the code only in the phase Step', () => {
    expect(linkStepOf(status())).toEqual({ display: 'Qr', data: 'qr-data' });
    expect(linkStepOf(status({ display: 'Code', data: 'K7QW-M2ZP' }))).toEqual({ display: 'Code', data: 'K7QW-M2ZP' });
    expect(linkStepOf(status({ phase: 'Waiting' }))).toBeNull();
    expect(linkStepOf(status({ phase: 'Done' }))).toBeNull();
  });

  it('hands on nothing for empty data or a display it does not know', () => {
    expect(linkStepOf(status({ data: '' }))).toBeNull();
    expect(linkStepOf(status({ data: null }))).toBeNull();
    expect(linkStepOf(status({ display: 'Image' as never }))).toBeNull();
  });
});

describe('isStartedLink', () => {
  it('needs a link id and an end time', () => {
    expect(isStartedLink({ linkId: 'l-1', expiresUtc: '2026-12-03T10:03:00Z' })).toBe(true);
    expect(isStartedLink({ linkId: '', expiresUtc: '2026-12-03T10:03:00Z' })).toBe(false);
    expect(isStartedLink({ linkId: 'l-1' })).toBe(false);
    expect(isStartedLink(null)).toBe(false);
  });
});

describe('linkRefusalKindOf', () => {
  it('reads the kind text of a body and nothing else', () => {
    expect(linkRefusalKindOf({ kind: 'LinkPending' })).toBe('LinkPending');
    expect(linkRefusalKindOf({ kind: 'StillLinked' })).toBe('StillLinked');
    expect(linkRefusalKindOf({ kind: '' })).toBeNull();
    expect(linkRefusalKindOf({ kind: 3 })).toBeNull();
    expect(linkRefusalKindOf('LinkPending')).toBeNull();
  });
});
