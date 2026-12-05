// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One active sign-in of the owner as the device list shows it: never the session id of a cookie, only the device in the closed
 * vocabulary of the API.
 * @param id - The id of the session row (not the cookie value)
 * @param platform - Device type: Unknown, IPhone, IPad, Android, Windows, MacOs or Linux
 * @param browser - Browser: Other, Safari, Chrome, Edge or Firefox
 * @param authMethod - How the sign-in was proven: Password, PasswordTotp or PasswordRecoveryCode
 * @param createdUtc - When the owner signed in (UTC)
 * @param lastSeenUtc - When the session was used last (UTC, written at most once a minute)
 * @param createdIp - The client address at the sign-in; null when unknown
 * @param current - True for the session of this browser
 */
export interface OwnerDevice {
  readonly id: string;
  readonly platform: string;
  readonly browser: string;
  readonly authMethod: string;
  readonly createdUtc: string;
  readonly lastSeenUtc: string;
  readonly createdIp: string | null;
  readonly current: boolean;
}
