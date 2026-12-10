// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { openLinksActionLabelKey, openLinksEnabled, openLinksNeedsRenewal, openLinksStateKey } from './open-links-state.helper';

describe('open links state', () => {
  it.each([
    [undefined, 'mailboxes.open-links.not-set-up', 'mailboxes.action.open-links-label'],
    ['NotSetUp', 'mailboxes.open-links.not-set-up', 'mailboxes.action.open-links-label'],
    ['Enabled', 'mailboxes.open-links.enabled', 'mailboxes.action.open-links-again-label'],
    ['NeedsRenewal', 'mailboxes.open-links.needs-renewal', 'mailboxes.action.open-links-again-label'],
    ['SomethingNew', 'mailboxes.open-links.not-set-up', 'mailboxes.action.open-links-label'],
  ])('maps %s to its state text and its command label', (state, stateKey, labelKey) => {
    expect(openLinksStateKey(state)).toBe(stateKey);
    expect(openLinksActionLabelKey(state)).toBe(labelKey);
  });

  it.each([
    [undefined, false],
    ['NotSetUp', false],
    ['Enabled', false],
    ['NeedsRenewal', true],
  ])('says for %s that a new setup is needed: %s', (state, needed) => {
    expect(openLinksNeedsRenewal(state)).toBe(needed);
  });

  it.each([
    [undefined, 'mailboxes.open-links.declined'],
    ['NotSetUp', 'mailboxes.open-links.declined'],
    ['NeedsRenewal', 'mailboxes.open-links.declined'],
    ['Enabled', 'mailboxes.open-links.enabled'],
  ])('says for %s with "do not ask again" that the notes open the inbox, unless the links are set up', (state, key) => {
    expect(openLinksStateKey(state, true)).toBe(key);
  });

  it.each([
    [undefined, false],
    ['NotSetUp', false],
    ['NeedsRenewal', false],
    ['Enabled', true],
  ])('says for %s whether the open links are set up: %s', (state, enabled) => {
    expect(openLinksEnabled(state)).toBe(enabled);
  });

  it.each([undefined, 'NotSetUp', 'Enabled', 'NeedsRenewal'])('names the missing sign-in instead of the setup for %s', (state) => {
    expect(openLinksActionLabelKey(state, true)).toBe('mailboxes.action.open-links-sign-in-first-label');
  });
});
