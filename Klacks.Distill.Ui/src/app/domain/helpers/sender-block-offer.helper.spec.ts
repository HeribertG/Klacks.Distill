// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { noteOf } from '../../testing/note.testing';
import { offersHideSender, senderDomainOf } from './sender-block-offer.helper';

describe('offersHideSender', () => {
  it('offers it for a mail note with a sender address', () => {
    expect(offersHideSender(noteOf({ fromMailbox: true }))).toBe(true);
  });

  it('offers it for a notification mail of a service, whose platform is the service', () => {
    expect(offersHideSender(noteOf({ fromMailbox: true, platform: 'LinkedIn', serviceAuthenticity: 'Verified' }))).toBe(true);
  });

  it('does not offer it for a note that is not from a mailbox, also when the field is missing', () => {
    expect(offersHideSender(noteOf({ fromMailbox: false }))).toBe(false);
    expect(offersHideSender(noteOf())).toBe(false);
  });

  it('does not offer it without a sender address', () => {
    expect(offersHideSender(noteOf({ fromMailbox: true, senderAddress: '' }))).toBe(false);
    expect(offersHideSender(noteOf({ fromMailbox: true, senderAddress: '  ' }))).toBe(false);
  });

  it('never offers it for a forged sender', () => {
    expect(offersHideSender(noteOf({ fromMailbox: true, serviceAuthenticity: 'Failed' }))).toBe(false);
  });
});

describe('senderDomainOf', () => {
  it('gives the part after the last "@" in lower case', () => {
    expect(senderDomainOf('Jobs-Noreply@LinkedIn.com')).toBe('linkedin.com');
    expect(senderDomainOf('"a@b"@example.org')).toBe('example.org');
  });

  it('gives no domain for an address without one', () => {
    expect(senderDomainOf('no-domain')).toBeNull();
    expect(senderDomainOf('name@')).toBeNull();
  });
});
