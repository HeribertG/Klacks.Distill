// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Splits the Base32 key of an authenticator into groups of four characters, so it is easier to type by hand (the apps ignore the
 * spaces).
 * @param key - The Base32 key as the API answers it
 */
const KEY_GROUP_LENGTH = 4;

export function groupTotpKey(key: string): string {
  const groups: string[] = [];
  for (let index = 0; index < key.length; index += KEY_GROUP_LENGTH) groups.push(key.slice(index, index + KEY_GROUP_LENGTH));
  return groups.join(' ');
}