// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { OWNER_USERNAME } from '../constants/owner-username.constants';
import { apiKeyIdentity, mailboxIdentity } from './secret-identity.helper';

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
});
