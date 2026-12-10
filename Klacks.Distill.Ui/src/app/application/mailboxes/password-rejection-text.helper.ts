// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The text of a rejected mailbox password for the mail server of the mailbox. For a server whose provider has a password hint
 * (mailProviderHint: Hostpoint, GMX, WEB.DE, Gmail, Yahoo, iCloud, Zoho, Infomaniak, Bluewin) the generic sentence about app
 * passwords gives way to a short one, and the provider's own hint is the advice; any other text key, and the rejection at a server
 * without a hint, stay as they are without advice.
 * @param key - The text key of the test result or of the last error
 * @param host - The IMAP server name of the mailbox; null or undefined for none
 */
import { mailProviderHint } from '../../domain/helpers/mail-provider-hint.helper';
import { PasswordRejectionText } from './password-rejection-text.interface';
import { PROVIDER_PASSWORD_REJECTION_KEYS } from './password-rejection-keys.constants';

export function passwordRejectionText(key: string, host: string | null | undefined): PasswordRejectionText {
  if (!Object.hasOwn(PROVIDER_PASSWORD_REJECTION_KEYS, key)) return { key, adviceKey: null };
  const hint = mailProviderHint(host);
  return hint === null ? { key, adviceKey: null } : { key: PROVIDER_PASSWORD_REJECTION_KEYS[key], adviceKey: hint.textKey };
}
