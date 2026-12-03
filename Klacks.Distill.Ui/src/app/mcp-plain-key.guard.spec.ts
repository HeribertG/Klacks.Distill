// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard for the one-time key of an external AI tool: the API shows it once, in the answer to creating it, and the page may hold it
 * only in the dialog that created it. The field plainKey is named in exactly three production files (the answer interface and the
 * dialog's class and template); the types that carry it (McpKeyCreated and McpKeyCreateResult) are named only in a short list of
 * files, and no other file about the access for tools reads a created key or keeps one in a signal; no file about the access for
 * external AI tools touches browser storage, the history or the address; the dialog never logs, toasts, navigates, opens a window,
 * shares, sets the title or hands the key to the opener, shows it only as the text of an element (never in an attribute, never
 * bound with "as"), and sets it to null when it closes and when it is destroyed.
 */
import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './testing/source-files.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const KNOWN_FILE = 'src/app/app.config.ts';
const KEY_FIELD = /\bplainKey\b/;
const DIALOG_CLASS = 'src/app/presentation/workplace/mcp/mcp-key-dialog.component.ts';
const DIALOG_TEMPLATE = 'src/app/presentation/workplace/mcp/mcp-key-dialog.component.html';
const KEY_ANSWER = 'src/app/domain/models/mcp/mcp-key-created.interface.ts';
const ALLOWED_FILES: readonly string[] = [DIALOG_CLASS, DIALOG_TEMPLATE, KEY_ANSWER];
const MCP_FILE = /(?:^|\/)(?:mcp|data-mcp|create-mcp)(?:[-./]|$)|\/mcp\/|mcp-[a-z-]+\.(?:ts|html|scss)$/;
const KEY_TYPES = /\bMcpKeyCreated\b|\bMcpKeyCreateResult\b/;
const KEY_TYPE_FILES: readonly string[] = [
  KEY_ANSWER,
  'src/app/application/mcp/mcp-key-create-result.interface.ts',
  'src/app/infrastructure/api/data-mcp.service.ts',
  'src/app/application/mcp/mcp-settings-page.service.ts',
  DIALOG_CLASS,
];
const STRING_LITERAL = /'(?:[^'\\\n]|\\.)*'|"(?:[^"\\\n]|\\.)*"|`(?:[^`\\]|\\.)*`/g;
const KEY_ACCESS_OUTSIDE: readonly { name: string; pattern: RegExp }[] = [
  { name: 'a created key read', pattern: /\.\s*created\b/ },
  { name: 'a created key in a signal', pattern: /\bsignal\s*<\s*(?:McpKeyCreated|McpKeyCreateResult)\b/ },
];
const BROWSER_MEMORY: readonly { name: string; pattern: RegExp }[] = [
  { name: 'localStorage', pattern: /\blocalStorage\b/ },
  { name: 'sessionStorage', pattern: /\bsessionStorage\b/ },
  { name: 'StorageKeys', pattern: /\bStorageKeys\b/ },
  { name: 'indexedDB', pattern: /\bindexedDB\b/ },
  { name: 'document.cookie', pattern: /\bdocument\s*\.\s*cookie\b/ },
  { name: 'history', pattern: /\bhistory\s*\.\s*(?:state|pushState|replaceState)\b/ },
  { name: 'location', pattern: /\b(?:window\s*\.\s*)?location\s*\.\s*(?:href|hash|search|assign|replace)\b/ },
];
const DIALOG_FORBIDDEN: readonly { name: string; pattern: RegExp }[] = [
  { name: 'console', pattern: /\bconsole\s*\./ },
  { name: 'a toast', pattern: /\bToastService\b|\.show(?:Success|Error|Info)\s*\(/ },
  { name: 'the router', pattern: /\bRouter\b|\.navigate(?:ByUrl)?\s*\(/ },
  { name: 'a result handed to the opener', pattern: /\bactiveModal\s*\.\s*close\s*\(\s*[^)\s]/ },
  { name: 'a reason handed to the opener', pattern: /\bdismiss\s*\(\s*[^)\s]/ },
  { name: 'the document title', pattern: /\bdocument\s*\.\s*title\b|\bTitle\b/ },
  { name: 'a new window', pattern: /\bwindow\s*\.\s*open\s*\(/ },
  { name: 'sharing', pattern: /\bnavigator\s*\.\s*share\s*\(/ },
];
const ELEMENT_TEXT = />\s*\{\{\s*plainKey\(\)\s*\}\}\s*</g;
const NULL_CHECK = /@if\s*\(\s*plainKey\(\)\s*!==\s*null\s*\)/g;
const CLEARED = /\bplainKey\s*\.\s*set\s*\(\s*null\s*\)/g;
const MINIMUM_CLEARINGS = 2;
const ON_DESTROY = /\bonDestroy\b|\bngOnDestroy\b/;

const toPosix = (value: string): string => value.split('\\').join('/');
const isProduction = (path: string): boolean =>
  (path.endsWith('.ts') || path.endsWith('.html')) &&
  !path.endsWith('.spec.ts') &&
  !path.endsWith('.testing.ts') &&
  !path.endsWith('.d.ts') &&
  !toPosix(path).includes('/testing/');

export const namesPlainKey = (source: string): boolean => KEY_FIELD.test(source);
export const isMcpFile = (path: string): boolean => MCP_FILE.test(toPosix(path));
export const browserMemoryIn = (source: string): string[] => BROWSER_MEMORY.filter(({ pattern }) => pattern.test(source)).map(({ name }) => name);
export const forbiddenInDialog = (source: string): string[] => DIALOG_FORBIDDEN.filter(({ pattern }) => pattern.test(source)).map(({ name }) => name);
export const templateLinesNotShowingAsText = (template: string): string[] =>
  template
    .replace(ELEMENT_TEXT, '><')
    .replace(NULL_CHECK, '')
    .split('\n')
    .filter((line) => KEY_FIELD.test(line))
    .map((line) => line.trim());
export const namesKeyType = (source: string): boolean => KEY_TYPES.test(source);
export const keyAccessOutsideTheDialog = (source: string): string[] => {
  const code = source.replace(STRING_LITERAL, "''");
  return KEY_ACCESS_OUTSIDE.filter(({ pattern }) => pattern.test(code)).map(({ name }) => name);
};
export const clearingsIn = (source: string): number => source.match(CLEARED)?.length ?? 0;

describe('the one-time key of an external AI tool', () => {
  const files = collectFiles(join(UI_ROOT, 'src'), isProduction, BUILD_OUTPUT_FOLDERS).map((file) => ({
    path: toPosix(relative(UI_ROOT, file)),
    source: readFileSync(file, 'utf8'),
  }));
  const sourceOf = (path: string): string => files.find((file) => file.path === path)?.source ?? '';

  describe('rule', () => {
    it('finds the field, the files about the access for tools and the browser memory', () => {
      expect(namesPlainKey('const x = created.plainKey;')).toBe(true);
      expect(namesPlainKey('const plainKeys = 1;')).toBe(false);
      expect(isMcpFile('src/app/presentation/workplace/mcp/mcp-key-dialog.component.ts')).toBe(true);
      expect(isMcpFile('src/app/infrastructure/api/data-mcp.service.ts')).toBe(true);
      expect(isMcpFile('src/app/application/mcp/mcp-settings-page.service.ts')).toBe(true);
      expect(isMcpFile('src/app/domain/helpers/mcp-error-key.helper.ts')).toBe(true);
      expect(isMcpFile('src/app/domain/models/mcp/mcp-key-created.interface.ts')).toBe(true);
      expect(isMcpFile('src/app/presentation/workplace/notes/notes.component.ts')).toBe(false);
      expect(browserMemoryIn('localStorage.setItem("k", key); history.pushState({ key }, "")')).toEqual(['localStorage', 'history']);
      expect(browserMemoryIn('window.location.hash = key')).toEqual(['location']);
      expect(browserMemoryIn('const stored = this.page.keys();')).toEqual([]);
    });

    it('finds what the dialog must not do', () => {
      expect(forbiddenInDialog('console.error(this.plainKey())')).toEqual(['console']);
      expect(forbiddenInDialog('this.toast.showSuccess(this.plainKey())')).toEqual(['a toast']);
      expect(forbiddenInDialog('this.router.navigate(["x", key])')).toEqual(['the router']);
      expect(forbiddenInDialog('this.activeModal.close(created)')).toEqual(['a result handed to the opener']);
      expect(forbiddenInDialog('this.activeModal.close()')).toEqual([]);
      expect(forbiddenInDialog('this.activeModal.dismiss(created)')).toEqual(['a reason handed to the opener']);
      expect(forbiddenInDialog('this.activeModal.dismiss()')).toEqual([]);
      expect(forbiddenInDialog('document.title = key')).toEqual(['the document title']);
      expect(forbiddenInDialog('this.title.setTitle(key)')).toEqual([]);
      expect(forbiddenInDialog('private readonly title = inject(Title);')).toEqual(['the document title']);
      expect(forbiddenInDialog('window.open("x?" + key)')).toEqual(['a new window']);
      expect(forbiddenInDialog('navigator.share({ text: key })')).toEqual(['sharing']);
    });

    it('lets the template show the key only as the text of an element', () => {
      expect(templateLinesNotShowingAsText('<code>{{ plainKey() }}</code>\n@if (plainKey() !== null) {')).toEqual([]);
      expect(templateLinesNotShowingAsText('<code [attr.aria-label]="plainKey()"></code>')).toEqual(['<code [attr.aria-label]="plainKey()"></code>']);
      expect(templateLinesNotShowingAsText('<input [value]="plainKey()" />')).toEqual(['<input [value]="plainKey()" />']);
      expect(templateLinesNotShowingAsText('<a [href]="\'x?\' + plainKey()">{{ plainKey() }}</a>')).toHaveLength(1);
      expect(templateLinesNotShowingAsText('<code title="{{ plainKey() }}">x</code>')).toHaveLength(1);
      expect(templateLinesNotShowingAsText('<code aria-label="{{ plainKey() }}">x</code>')).toHaveLength(1);
      expect(templateLinesNotShowingAsText('@if (plainKey(); as shown) {')).toEqual(['@if (plainKey(); as shown) {']);
      expect(templateLinesNotShowingAsText('<code>\n  {{ plainKey() }}\n</code>')).toEqual([]);
    });

    it('limits the types that carry the key to a short list of files and keeps a created key out of the rest', () => {
      expect(namesKeyType('import { McpKeyCreated } from "x";')).toBe(true);
      expect(namesKeyType('McpKeyCreateResult')).toBe(true);
      expect(namesKeyType('McpKeyCreatedList')).toBe(false);
      expect(keyAccessOutsideTheDialog('const k = result.created.plainKey;')).toEqual(['a created key read']);
      expect(keyAccessOutsideTheDialog('const k = result?.created;')).toEqual(['a created key read']);
      expect(keyAccessOutsideTheDialog("const text = 'mcp.created.title';")).toEqual([]);
      expect(keyAccessOutsideTheDialog('readonly last = signal<McpKeyCreated | null>(null);')).toEqual(['a created key in a signal']);
      expect(keyAccessOutsideTheDialog('readonly last = signal<McpKeyCreateResult | null>(null);')).toEqual(['a created key in a signal']);
      expect(keyAccessOutsideTheDialog('const createdUtc = key.createdUtc;')).toEqual([]);
    });

    it('counts the places that set the key to null', () => {
      expect(clearingsIn('this.plainKey.set(null); this.plainKey.set( null );')).toBe(MINIMUM_CLEARINGS);
      expect(clearingsIn('this.plainKey.set(value)')).toBe(0);
    });
  });

  it('scans the app', () => {
    expect(files.map((file) => file.path)).toContain(KNOWN_FILE);
    expect(files.filter((file) => isMcpFile(file.path)).length).toBeGreaterThan(0);
  });

  it('names plainKey only in the answer interface and in the dialog that creates the key', () => {
    const named = files.filter((file) => namesPlainKey(file.source)).map((file) => file.path);

    expect(named.sort()).toEqual([...ALLOWED_FILES].sort());
  });

  it('names the types that carry the key only in the model files, the data service, the page service and the dialog', () => {
    const named = files.filter((file) => namesKeyType(file.source)).map((file) => file.path);

    expect(named.every((path) => KEY_TYPE_FILES.includes(path))).toBe(true);
    expect(named).toContain(KEY_ANSWER);
  });

  it('lets no other file about the access for tools read a created key or keep one in a signal', () => {
    const offenders = files
      .filter((file) => isMcpFile(file.path) && !KEY_TYPE_FILES.includes(file.path))
      .map((file) => ({ path: file.path, found: keyAccessOutsideTheDialog(file.source) }))
      .filter((file) => file.found.length > 0)
      .map((file) => `${file.path}: ${file.found.join(', ')}`);

    expect(offenders).toEqual([]);
  });

  it('keeps every file about the access for tools away from browser storage, the history and the address', () => {
    const offenders = files
      .filter((file) => isMcpFile(file.path))
      .map((file) => ({ path: file.path, found: browserMemoryIn(file.source) }))
      .filter((file) => file.found.length > 0)
      .map((file) => `${file.path}: ${file.found.join(', ')}`);

    expect(offenders).toEqual([]);
  });

  it('keeps the dialog from logging, toasting, navigating and handing the key to the opener', () => {
    expect(forbiddenInDialog(sourceOf(DIALOG_CLASS))).toEqual([]);
    expect(sourceOf(DIALOG_CLASS)).not.toBe('');
  });

  it('shows the key in the template only as the text of an element, never in an attribute', () => {
    expect(sourceOf(DIALOG_TEMPLATE)).not.toBe('');
    expect(templateLinesNotShowingAsText(sourceOf(DIALOG_TEMPLATE))).toEqual([]);
  });

  it('sets the key to null when the dialog closes and when it is destroyed', () => {
    const source = sourceOf(DIALOG_CLASS);

    expect(clearingsIn(source)).toBeGreaterThanOrEqual(MINIMUM_CLEARINGS);
    expect(ON_DESTROY.test(source)).toBe(true);
  });
});
