// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Returns the address of a reply on Hacker News only when it is exactly the link the API builds, "https://news.ycombinator.com/item?id=<id>":
 * https, the host news.ycombinator.com (as the URL parser normalises it), no user name, password, port or fragment, the path /item, a
 * query with the one parameter "id" and an item id of 1 to 18 digits without a leading zero. Everything else gives null, so the button
 * stays away rather than trusting the note's own address. The API builds and checks the address already; this is the second check in the browser.
 * @param value - The openUrl of a note, null when the note has none
 */
import { HackerNewsConstants } from '../constants/hacker-news.constants';
import { safeHttpsUrl } from './safe-https-url.helper';

const ITEM_PATH = '/item';
const ID_PARAMETER = 'id';
const NOTHING = '';
const ITEM_ID = /^[1-9][0-9]{0,17}$/;

export function safeHackerNewsOpenUrl(value: string | null): string | null {
  if (value === null) return null;
  const checked = safeHttpsUrl(value, [HackerNewsConstants.OPEN_HOST]);
  if (checked === null) return null;
  const url = new URL(checked);
  if (url.pathname !== ITEM_PATH || url.hash !== NOTHING) return null;
  const parameters = Array.from(url.searchParams.keys());
  const id = url.searchParams.get(ID_PARAMETER);
  return parameters.length === 1 && id !== null && ITEM_ID.test(id) ? url.href : null;
}
