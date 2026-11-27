// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

const HOST_SEPARATOR = '.';
const MICROSOFT_ROOT = 'microsoft.com';
const MICROSOFT_ONLINE_ROOT = 'microsoftonline.com';
const LIVE_ROOT = 'live.com';
const WEB_LABEL = 'www';
const LOGIN_LABEL = 'login';

const hostOf = (...parts: readonly string[]): string => parts.join(HOST_SEPARATOR);

export const MICROSOFT_SIGN_IN_HOSTS: readonly string[] = [
  MICROSOFT_ROOT,
  hostOf(WEB_LABEL, MICROSOFT_ROOT),
  hostOf(LOGIN_LABEL, MICROSOFT_ROOT),
  hostOf(LOGIN_LABEL, MICROSOFT_ONLINE_ROOT),
  hostOf(LOGIN_LABEL, LIVE_ROOT),
];
