// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard for the development proxy (proxy.conf.json): the dev server on localhost:4200 forwards /api to the API on 127.0.0.1:5080
 * and must hand the API the target's host name (changeOrigin). The API forwards every request for the host name localhost to its
 * own address with 308, so a proxied call that kept the browser's host localhost:4200 would be redirected away from the dev server.
 * Because the API then sees an allowed host for every proxied call, the dev server itself must keep refusing foreign host names (DNS
 * rebinding): it listens on localhost only and never widens allowedHosts or switches the host check off.
 */
import { readFileSync } from 'fs';
import { dirname, resolve } from 'path';
import { fileURLToPath } from 'url';

const UI_ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');
const PROXY_FILE = resolve(UI_ROOT, 'proxy.conf.json');
const ANGULAR_FILE = resolve(UI_ROOT, 'angular.json');
const DEV_SERVER_HOST = 'localhost';
const HOST_CHECK_SETTINGS: readonly string[] = ['allowedHosts', 'disableHostCheck'];
const API_PREFIX = '/api';
const LOOPBACK_TARGET = 'http://127.0.0.1:5080';

interface ProxyEntry {
  target: string;
  changeOrigin: boolean;
}

describe('dev proxy host guard', () => {
  const config = JSON.parse(readFileSync(PROXY_FILE, 'utf-8')) as Record<string, ProxyEntry>;

  it('forwards /api to the API on 127.0.0.1 with the host name of the target', () => {
    expect(config[API_PREFIX]?.target).toBe(LOOPBACK_TARGET);
    expect(config[API_PREFIX]?.changeOrigin).toBe(true);
  });

  it('keeps the dev server on localhost with its host check untouched', () => {
    const angular = readFileSync(ANGULAR_FILE, 'utf-8');
    const hosts = [...angular.matchAll(/"host"\s*:\s*"([^"]*)"/g)].map((match) => match[1]);

    expect(hosts.length).toBeGreaterThan(0);
    expect(hosts.every((host) => host === DEV_SERVER_HOST)).toBe(true);
    for (const setting of HOST_CHECK_SETTINGS) {
      expect(angular).not.toContain(`"${setting}"`);
    }
  });
});
