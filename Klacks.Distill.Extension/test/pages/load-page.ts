// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { vi } from 'vitest';
import { settle } from '../fakes/fake-chrome.js';
import { readText } from '../guards/project-files.js';

const SCRIPT_TAG = 'SCRIPT';

export async function loadPage(name: 'popup' | 'manage'): Promise<void> {
  const parsed = new DOMParser().parseFromString(readText(`static/pages/${name}.html`), 'text/html');
  const nodes = Array.from(parsed.body.childNodes).filter((node) => node.nodeName !== SCRIPT_TAG);
  document.body.replaceChildren(...nodes.map((node) => document.importNode(node, true)));
  vi.resetModules();
  if (name === 'popup') await import('../../src/pages/popup.js');
  else await import('../../src/pages/manage.js');
  await settle();
}

export function element<T extends HTMLElement>(id: string): T {
  const found = document.getElementById(id);
  if (found === null) throw new Error(`no element with id ${id}`);
  return found as T;
}

export function shown(id: string): boolean {
  for (let node: HTMLElement | null = element(id); node !== null; node = node.parentElement) if (node.hidden) return false;
  return true;
}

export async function type(id: string, value: string): Promise<void> {
  const field = element<HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement>(id);
  field.value = value;
  field.dispatchEvent(new Event('input', { bubbles: true }));
  field.dispatchEvent(new Event('change', { bubbles: true }));
  await settle();
}

export async function press(target: string | HTMLElement): Promise<void> {
  (typeof target === 'string' ? element(target) : target).click();
  await settle();
}
