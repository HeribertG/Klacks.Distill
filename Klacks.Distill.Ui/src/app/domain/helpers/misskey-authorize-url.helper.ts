// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Returns the consent page of a Misskey authorisation (MiAuth) only when it is exactly the link the API builds,
 * "https://<server>/miauth/<UUID v4>?name=Klacks Distill (read-only)&permission=read:notifications,read:chat", on the host of the
 * server the owner typed (or of the stored account) and nowhere else: https, a host that equals the server host as the URL parser
 * normalises it, no user name, password, port or fragment, and exactly the two query keys with exactly these values (compared after
 * decoding, so either encoding of the parentheses passes). Anything else gives null, and the dialog then shows no link at all: the
 * address holds the session and is shown nowhere else. The API builds the link already; this is the second check in the browser.
 * @param value - The authorizeUrl of the start answer
 * @param server - The server as typed (a host name or an https address of it) or the host of the stored account
 */
import { MisskeyConstants } from '../constants/misskey.constants';
import { forumHostOf } from './discourse-activation-url.helper';

const HTTPS_PROTOCOL = 'https:';
const NOTHING = '';
const AUTHORIZE_PATH = /^\/miauth\/[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/;
const QUERY_KEY_COUNT = 2;

export function safeMisskeyAuthorizeUrl(value: string, server: string | null): string | null {
  const host = forumHostOf(server);
  if (host === null) return null;
  let url: URL;
  try {
    url = new URL(value);
  } catch {
    return null;
  }
  if (url.protocol !== HTTPS_PROTOCOL || url.username !== NOTHING || url.password !== NOTHING || url.port !== NOTHING) return null;
  if (url.hash !== NOTHING || url.hostname.toLowerCase() !== host || !AUTHORIZE_PATH.test(url.pathname)) return null;
  return queryIsExact(url) ? url.href : null;
}

function queryIsExact(url: URL): boolean {
  const keys = Array.from(url.searchParams.keys());
  return (
    keys.length === QUERY_KEY_COUNT &&
    url.searchParams.getAll(MisskeyConstants.NAME_PARAMETER).join() === MisskeyConstants.APPLICATION_NAME &&
    url.searchParams.getAll(MisskeyConstants.PERMISSION_PARAMETER).join() === MisskeyConstants.PERMISSIONS
  );
}
