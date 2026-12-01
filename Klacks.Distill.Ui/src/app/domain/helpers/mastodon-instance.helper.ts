// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Check of the instance a Mastodon account is made for, before anything is sent, as an i18n key (null = fine). The rule is the
 * one of the API: a bare host name (mastodon.example) or an https address of it, nothing else. Refused with an own sentence each:
 * an empty or overlong text, another scheme than https, a port (also 443), a path, query, fragment or user info (one closing
 * slash is fine), an IP address (v4, v6 or all-numeric), a name of a single label (also "localhost") and the suffixes .local,
 * .localhost, .internal, .lan, .home.arpa, .test and .invalid. Letters and digits are not judged beyond the shape of the labels,
 * so a name with non-ASCII letters goes on to the API. The API checks again and remains the authority; the text is never
 * repeated in a message.
 * @param text - The text of the instance field
 */
import { MastodonConstants } from '../constants/mastodon.constants';

const EMPTY_KEY = 'mastodon-add.error.instance-empty';
const INVALID_KEY = 'mastodon-add.error.instance-invalid';
const SCHEME_KEY = 'mastodon-add.error.instance-scheme';
const EXTRA_KEY = 'mastodon-add.error.instance-extra';
const PORT_KEY = 'mastodon-add.error.instance-port';
const IP_KEY = 'mastodon-add.error.instance-ip';
const SINGLE_LABEL_KEY = 'mastodon-add.error.instance-single-label';
const RESERVED_KEY = 'mastodon-add.error.instance-reserved';
const SCHEME_SEPARATOR = '://';
const HTTPS_SCHEME = 'https';
const SINGLE_SLASH = '/';
const AUTHORITY_END = /[/?#]/;
const USER_INFO = '@';
const PORT_SEPARATOR = ':';
const HOST_SEPARATOR = '.';
const BRACKET = '[';
const NUMERIC_LABEL = /^[0-9]+$/;
const HEX_LABEL = /^(?:0x[0-9a-f]*)$/i;
const LAST_CONTROL_CODE = 0x20;
const DELETE_CODE = 0x7f;
const FORBIDDEN_NAME_CHARACTERS: readonly string[] = ['"', "'", '<', '>', '\\', '^', '`', '{', '|', '}'];
const RESERVED_SUFFIXES: readonly string[] = ['.local', '.localhost', '.internal', '.lan', '.home.arpa', '.test', '.invalid'];

export function mastodonInstanceErrorKey(text: string): string | null {
  const trimmed = text.trim();
  if (trimmed === '') return EMPTY_KEY;
  if (trimmed.length > MastodonConstants.INSTANCE_MAX_LENGTH) return INVALID_KEY;
  const separator = trimmed.indexOf(SCHEME_SEPARATOR);
  let rest = trimmed;
  if (separator >= 0) {
    if (trimmed.slice(0, separator).toLowerCase() !== HTTPS_SCHEME) return SCHEME_KEY;
    rest = trimmed.slice(separator + SCHEME_SEPARATOR.length);
  } else if (/^[a-z][a-z0-9+.-]*:(?!\d+(?:[/?#]|$))/i.test(trimmed)) {
    return SCHEME_KEY;
  }
  const end = rest.search(AUTHORITY_END);
  const authority = end < 0 ? rest : rest.slice(0, end);
  const after = end < 0 ? '' : rest.slice(end);
  if (after !== '' && after !== SINGLE_SLASH) return EXTRA_KEY;
  if (authority.includes(USER_INFO)) return EXTRA_KEY;
  return hostErrorKey(authority.toLowerCase());
}

function hostErrorKey(host: string): string | null {
  if (host === '') return EMPTY_KEY;
  if (host.startsWith(BRACKET)) return IP_KEY;
  if (host.includes(PORT_SEPARATOR)) return PORT_KEY;
  if (!Array.from(host).every(isNameCharacter)) return INVALID_KEY;
  const labels = host.split(HOST_SEPARATOR);
  if (labels.some((label) => label === '')) return INVALID_KEY;
  if (labels.every((label) => NUMERIC_LABEL.test(label) || HEX_LABEL.test(label))) return IP_KEY;
  if (labels.length < 2) return SINGLE_LABEL_KEY;
  return RESERVED_SUFFIXES.some((suffix) => host.endsWith(suffix)) ? RESERVED_KEY : null;
}

function isNameCharacter(character: string): boolean {
  const code = character.codePointAt(0) ?? 0;
  return code > LAST_CONTROL_CODE && code !== DELETE_CODE && !FORBIDDEN_NAME_CHARACTERS.includes(character);
}
