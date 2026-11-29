// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { OWNER_USERNAME } from '../constants/owner-username.constants';
import { apiKeyIdentity, mailboxIdentity, slackTokenIdentity, speechKeyIdentity } from './secret-identity.helper';

describe('secret identity', () => {
  describe('mailboxIdentity', () => {
    it('is the user name of the mailbox, trimmed', () => {
      expect(mailboxIdentity('me@example.org')).toBe('me@example.org');
      expect(mailboxIdentity('  me@example.org ')).toBe('me@example.org');
    });

    it.each(['owner', 'OWNER', 'Owner', ' owner ', 'oWnEr'])('never equals the owner of Distill, also not for the mailbox user name %j', (userName) => {
      const identity = mailboxIdentity(userName);

      expect(identity.toLowerCase()).not.toBe(OWNER_USERNAME);
      expect(identity).toBe(`mailbox:${userName.trim()}`);
    });

    it('does not turn an empty user name into the owner', () => {
      expect(mailboxIdentity('')).toBe('mailbox:');
      expect(mailboxIdentity('   ')).toBe('mailbox:');
    });
  });

  describe('apiKeyIdentity', () => {
    it('is the fixed text "api-key:" and the id of the provider', () => {
      expect(apiKeyIdentity('deepseek')).toBe('api-key:deepseek');
    });

    it('is never the owner', () => {
      expect(apiKeyIdentity('owner')).toBe('api-key:owner');
      expect(apiKeyIdentity('')).not.toBe(OWNER_USERNAME);
    });
  });

  describe('slackTokenIdentity', () => {
    it('is the fixed text "slack-token:" and the name of the account, trimmed', () => {
      expect(slackTokenIdentity(' Team Muster ')).toBe('slack-token:Team Muster');
    });

    it.each(['', 'owner', 'OWNER'])('is never the owner, also for the name %j', (name) => {
      expect(slackTokenIdentity(name).toLowerCase()).not.toBe(OWNER_USERNAME);
      expect(slackTokenIdentity(name).startsWith('slack-token:')).toBe(true);
    });
  });

  describe('speechKeyIdentity', () => {
    it('is the fixed text of the Klacks.Stt key and never the owner', () => {
      expect(speechKeyIdentity()).toBe('speech-key:klacks-stt');
      expect(speechKeyIdentity()).not.toBe(OWNER_USERNAME);
    });
  });
});
