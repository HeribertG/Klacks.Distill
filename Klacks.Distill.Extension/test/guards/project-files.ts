// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { dirname, join, relative, sep } from 'node:path';
import { fileURLToPath } from 'node:url';

export const PROJECT_ROOT = join(dirname(fileURLToPath(import.meta.url)), '..', '..');

export function listFiles(folder: string, extension: string): string[] {
  const start = join(PROJECT_ROOT, folder);
  if (!existsSync(start)) return [];
  return readdirSync(start, { recursive: true, withFileTypes: true })
    .filter((entry) => entry.isFile() && entry.name.endsWith(extension))
    .map((entry) => relative(PROJECT_ROOT, join(entry.parentPath, entry.name)).split(sep).join('/'))
    .sort();
}

export function readText(file: string): string {
  return readFileSync(join(PROJECT_ROOT, file), 'utf8');
}

export function readBytes(file: string): Uint8Array {
  return readFileSync(join(PROJECT_ROOT, file));
}

export function exists(file: string): boolean {
  return existsSync(join(PROJECT_ROOT, file));
}

export function lines(text: string): string[] {
  return text.split(/\r?\n/);
}
