// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import * as ts from 'typescript';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './testing/source-files.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const toPosix = (value: string): string => value.split('\\').join('/');
const KNOWN_FILE = 'src/app/app.config.ts';
const SCANNED_ROOTS: readonly string[] = ['src'];
const TYPESCRIPT_EXTENSION = '.ts';
const SPEC_SUFFIX = '.spec.ts';
const RETRY_OPERATORS: readonly string[] = ['retry', 'retryWhen'];
const WRITING_HTTP_CALL = /\.(?:post|put|delete|patch)\s*(?:<[^(]*?>)?\s*\(|\.request\s*(?:<[^(]*?>)?\s*\(\s*['"`](?:POST|PUT|DELETE|PATCH)/;
const INTERCEPTOR_SUFFIX = '.interceptor.ts';
const HTTP_INFRASTRUCTURE_FOLDER = 'infrastructure/http/';
const RULE =
  'Distill never repeats a writing request: a refused write fails the same way again, and a repeated POST can create ' +
  'twice (a second mailbox, a second sign-in). An interceptor sees every request, writes included, so it must not retry ' +
  'at all. Remove the retry.';

const collectProductionFiles = (directory: string): string[] =>
  collectFiles(
    directory,
    (path) => path.endsWith(TYPESCRIPT_EXTENSION) && !path.endsWith(SPEC_SUFFIX),
    BUILD_OUTPUT_FOLDERS,
  );

const isRetryCall = (node: ts.Node): node is ts.CallExpression => {
  if (!ts.isCallExpression(node)) {
    return false;
  }
  const callee = node.expression;
  const name = ts.isIdentifier(callee) ? callee.text : ts.isPropertyAccessExpression(callee) ? callee.name.text : '';
  return RETRY_OPERATORS.includes(name);
};

const enclosingStatement = (node: ts.Node): ts.Node => {
  let current = node;
  while (current.parent && !ts.isStatement(current)) {
    current = current.parent;
  }
  return current;
};

const parse = (source: string): ts.SourceFile => ts.createSourceFile('source.ts', source, ts.ScriptTarget.Latest, true);

const hasRetryOnWrite = (source: string): boolean => {
  if (!RETRY_OPERATORS.some((operator) => source.includes(operator))) {
    return false;
  }
  const file = parse(source);
  const visit = (node: ts.Node): boolean =>
    (isRetryCall(node) && WRITING_HTTP_CALL.test(enclosingStatement(node).getText(file))) ||
    ts.forEachChild(node, visit) === true;
  return visit(file);
};

const hasAnyRetry = (source: string): boolean => {
  if (!RETRY_OPERATORS.some((operator) => source.includes(operator))) {
    return false;
  }
  const visit = (node: ts.Node): boolean => isRetryCall(node) || ts.forEachChild(node, visit) === true;
  return visit(parse(source));
};

const isInterceptorPath = (path: string): boolean => {
  const posix = toPosix(path);
  return posix.endsWith(INTERCEPTOR_SUFFIX) || posix.includes(HTTP_INFRASTRUCTURE_FOLDER);
};

const hasForbiddenRetry = (path: string, source: string): boolean =>
  isInterceptorPath(path) ? hasAnyRetry(source) : hasRetryOnWrite(source);

describe('writing requests are not repeated blindly', () => {
  const files = SCANNED_ROOTS.flatMap((root) => collectProductionFiles(join(UI_ROOT, root)));

  describe('rule', () => {
    it('flags a retry on PUT, DELETE, PATCH and POST, also across line breaks and inside defer', () => {
      expect(hasRetryOnWrite('return this.http.put<X>(url, value).pipe(retry(3));')).toBe(true);
      expect(hasRetryOnWrite('return this.http\n  .delete(url)\n  .pipe(retry(1));')).toBe(true);
      expect(hasRetryOnWrite('return this.http.patch(url, {}).pipe(retry(RETRY_COUNT));')).toBe(true);
      expect(hasRetryOnWrite('return defer(() => this.http\n  .post<X>(url, value)\n  .pipe(retry(3), map(toModel)));')).toBe(true);
      expect(hasRetryOnWrite('return this.http.post(url, {}).pipe(retry({ count: 3 }));')).toBe(true);
    });

    it('flags a retry placed outside the call it repeats', () => {
      expect(hasRetryOnWrite('return defer(() => this.http.post(url, value)).pipe(retry(3));')).toBe(true);
      expect(hasRetryOnWrite('return defer(() => {\n  const body = wire(value);\n  return this.http.put(url, body);\n}).pipe(retry(3));')).toBe(true);
      expect(hasRetryOnWrite('return of(1).pipe(switchMap(() => this.http.post(url, value)), retry(3));')).toBe(true);
      expect(hasRetryOnWrite("return this.http.request('POST', url).pipe(rx.retry<X>(3));")).toBe(true);
      expect(hasRetryOnWrite('return this.http.post(url, {}).pipe(retryWhen((errors) => errors));')).toBe(true);
    });

    it('accepts a write without retry and a retry on GET', () => {
      expect(hasRetryOnWrite('return this.http.post<X>(url, value);')).toBe(false);
      expect(hasRetryOnWrite('return this.http.get<X>(url).pipe(retry(3));')).toBe(false);
    });

    it('does not carry a retry over from the next statement', () => {
      expect(hasRetryOnWrite('this.http.post(url, value);\nreturn this.http.get<X>(url).pipe(retry(3));')).toBe(false);
    });
  });

  it('scans the app', () => {
    expect(files.map((file) => toPosix(relative(UI_ROOT, file)))).toContain(KNOWN_FILE);
  });

  it('never puts a retry on a writing request', () => {
    const offenders = files
      .map((file) => toPosix(relative(UI_ROOT, file)))
      .filter((file) => hasForbiddenRetry(file, readFileSync(join(UI_ROOT, file), 'utf8')))
      .sort();

    expect(offenders, `${RULE}\n${offenders.join('\n')}`).toEqual([]);
  });
});
