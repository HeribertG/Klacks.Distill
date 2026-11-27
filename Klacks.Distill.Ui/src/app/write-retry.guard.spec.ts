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
const RETRY_OPERATORS: readonly string[] = ['retry', 'retryWhen', 'repeat', 'repeatWhen'];
const CATCH_OPERATOR = 'catchError';
const RXJS_MODULES: readonly string[] = ['rxjs', 'rxjs/operators'];
const MENTIONED_OPERATOR = /retry|repeat|catchError/;
const WRITING_HTTP_CALL = /\.(?:post|put|delete|patch)\s*(?:<[^(]*?>)?\s*\(|\.request\s*(?:<[^(]*?>)?\s*\(\s*['"`](?:POST|PUT|DELETE|PATCH)/;
const INTERCEPTOR_SUFFIX = '.interceptor.ts';
const HTTP_INFRASTRUCTURE_FOLDER = 'infrastructure/http/';
const CAUGHT_PARAMETER_INDEX = 1;
const RULE =
  'Distill never repeats a writing request: a refused write fails the same way again, and a repeated POST can create ' +
  'twice (a second mailbox, a second sign-in). An interceptor sees every request, writes included, so it must not retry ' +
  'or repeat at all (retry, retryWhen, repeat, repeatWhen, a renamed import of one of them, or a catchError that uses ' +
  'its caught observable). Remove the repetition.';

const collectProductionFiles = (directory: string): string[] =>
  collectFiles(
    directory,
    (path) => path.endsWith(TYPESCRIPT_EXTENSION) && !path.endsWith(SPEC_SUFFIX),
    BUILD_OUTPUT_FOLDERS,
  );

const parse = (source: string): ts.SourceFile => ts.createSourceFile('source.ts', source, ts.ScriptTarget.Latest, true);

const REPEATING_OPERATORS: readonly string[] = [...RETRY_OPERATORS, CATCH_OPERATOR];

const renamedRxjsImports = (file: ts.SourceFile): ReadonlyMap<string, string> => {
  const renamed = new Map<string, string>();
  for (const statement of file.statements) {
    if (
      !ts.isImportDeclaration(statement) ||
      !ts.isStringLiteral(statement.moduleSpecifier) ||
      !RXJS_MODULES.includes(statement.moduleSpecifier.text)
    ) {
      continue;
    }
    const bindings = statement.importClause?.namedBindings;
    if (!bindings || !ts.isNamedImports(bindings)) {
      continue;
    }
    for (const element of bindings.elements) {
      const original = (element.propertyName ?? element.name).text;
      if (REPEATING_OPERATORS.includes(original) && element.name.text !== original) {
        renamed.set(element.name.text, original);
      }
    }
  }
  return renamed;
};

const calleeName = (call: ts.CallExpression): string => {
  const callee = call.expression;
  return ts.isIdentifier(callee) ? callee.text : ts.isPropertyAccessExpression(callee) ? callee.name.text : '';
};

const usesCaughtObservable = (call: ts.CallExpression): boolean =>
  call.arguments.some((argument) => {
    if (!ts.isArrowFunction(argument) && !ts.isFunctionExpression(argument)) {
      return false;
    }
    const caught = argument.parameters[CAUGHT_PARAMETER_INDEX]?.name;
    if (!caught || !ts.isIdentifier(caught)) {
      return false;
    }
    const mentions = (node: ts.Node): boolean => (ts.isIdentifier(node) && node.text === caught.text) || ts.forEachChild(node, mentions) === true;
    return mentions(argument.body);
  });

const isRepeatingCall = (node: ts.Node, renamed: ReadonlyMap<string, string>): node is ts.CallExpression => {
  if (!ts.isCallExpression(node)) {
    return false;
  }
  const written = calleeName(node);
  const name = renamed.get(written) ?? written;
  return RETRY_OPERATORS.includes(name) || (name === CATCH_OPERATOR && usesCaughtObservable(node));
};

const enclosingStatement = (node: ts.Node): ts.Node => {
  let current = node;
  while (current.parent && !ts.isStatement(current)) {
    current = current.parent;
  }
  return current;
};

const hasRetryOnWrite = (source: string): boolean => {
  if (!MENTIONED_OPERATOR.test(source)) {
    return false;
  }
  const file = parse(source);
  const renamed = renamedRxjsImports(file);
  const visit = (node: ts.Node): boolean =>
    (isRepeatingCall(node, renamed) && WRITING_HTTP_CALL.test(enclosingStatement(node).getText(file))) ||
    ts.forEachChild(node, visit) === true;
  return visit(file);
};

const hasAnyRetry = (source: string): boolean => {
  if (!MENTIONED_OPERATOR.test(source)) {
    return false;
  }
  const file = parse(source);
  const renamed = renamedRxjsImports(file);
  const visit = (node: ts.Node): boolean => isRepeatingCall(node, renamed) || ts.forEachChild(node, visit) === true;
  return renamed.size > 0 || visit(file);
};

const isInterceptorPath = (path: string): boolean => {
  const posix = toPosix(path);
  return posix.endsWith(INTERCEPTOR_SUFFIX) || posix.includes(HTTP_INFRASTRUCTURE_FOLDER);
};

const hasForbiddenRetry = (path: string, source: string): boolean =>
  isInterceptorPath(path) ? hasAnyRetry(source) : hasRetryOnWrite(source);

describe('writing requests are not repeated blindly', () => {
  const files = SCANNED_ROOTS.flatMap((root) => collectProductionFiles(join(UI_ROOT, root)));
  const relativeFiles = files.map((file) => toPosix(relative(UI_ROOT, file)));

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

    it('flags repeat and repeatWhen on a write, which send the request again after it worked', () => {
      expect(hasRetryOnWrite('return this.http.post(url, {}).pipe(repeat(2));')).toBe(true);
      expect(hasRetryOnWrite('return defer(() => this.http.put(url, value)).pipe(repeat({ delay: 1000 }));')).toBe(true);
      expect(hasRetryOnWrite('return this.http.post(url, {}).pipe(repeatWhen((done) => done));')).toBe(true);
      expect(hasRetryOnWrite('return this.http.get<X>(url).pipe(repeat(2));')).toBe(false);
    });

    it('flags an operator imported under another name, found by the import and not by the call', () => {
      const renamedRetry = "import { retry as again } from 'rxjs';\nreturn this.http.post(url, {}).pipe(again(3));";
      const renamedFromOperators = "import { retryWhen as keepTrying, map } from 'rxjs/operators';\nreturn this.http.put(url, {}).pipe(keepTrying((e) => e));";
      const renamedRepeat = "import { repeat as encore } from 'rxjs';\nreturn defer(() => this.http.post(url, {})).pipe(encore(2));";
      expect(hasRetryOnWrite(renamedRetry)).toBe(true);
      expect(hasRetryOnWrite(renamedFromOperators)).toBe(true);
      expect(hasRetryOnWrite(renamedRepeat)).toBe(true);
    });

    it('does not take a function of the same name from another package for an rxjs operator that was renamed', () => {
      expect(hasRetryOnWrite("import { retry as again } from 'other-library';\nreturn this.http.post(url, {}).pipe(again(3));")).toBe(false);
      expect(hasRetryOnWrite("import { retry as again } from 'rxjs';\nreturn this.http.get(url).pipe(again(3));")).toBe(false);
    });

    it('flags a catchError that uses the caught observable, because that sends the request again', () => {
      expect(hasRetryOnWrite('return this.http.post(url, {}).pipe(catchError((error, caught) => caught));')).toBe(true);
      expect(hasRetryOnWrite('return this.http.put(url, {}).pipe(catchError((error, again) => { log(error); return again; }));')).toBe(true);
      expect(hasRetryOnWrite('return this.http.post(url, {}).pipe(catchError(function (error, caught) { return caught; }));')).toBe(true);
      expect(hasRetryOnWrite('return this.http.post(url, {}).pipe(catchError((error, caught) => timer(1000).pipe(switchMap(() => caught))));')).toBe(true);
      expect(hasRetryOnWrite("import { catchError as recover } from 'rxjs';\nreturn this.http.post(url, {}).pipe(recover((e, c) => c));")).toBe(true);
    });

    it('accepts a catchError that only turns the error into a value', () => {
      expect(hasRetryOnWrite('return this.http.post(url, {}).pipe(catchError((error) => of(null)));')).toBe(false);
      expect(hasRetryOnWrite('return this.http.post(url, {}).pipe(catchError((error, caught) => of(null)));')).toBe(false);
      expect(hasRetryOnWrite('return this.http.post(url, {}).pipe(catchError(() => throwError(() => new Error())));')).toBe(false);
      expect(hasRetryOnWrite('return this.http.get(url).pipe(catchError((error, caught) => caught));')).toBe(false);
    });

    it('accepts a write without retry and a retry on GET', () => {
      expect(hasRetryOnWrite('return this.http.post<X>(url, value);')).toBe(false);
      expect(hasRetryOnWrite('return this.http.get<X>(url).pipe(retry(3));')).toBe(false);
    });

    it('does not carry a retry over from the next statement', () => {
      expect(hasRetryOnWrite('this.http.post(url, value);\nreturn this.http.get<X>(url).pipe(retry(3));')).toBe(false);
    });
  });

  describe('rule in an interceptor and in the http infrastructure folder', () => {
    const GET_WITH_RETRY = 'return next(request).pipe(retry(2));';

    it('recognises an interceptor file and a file of the http infrastructure folder', () => {
      expect(isInterceptorPath('src/app/application/session/x.interceptor.ts')).toBe(true);
      expect(isInterceptorPath('src\\app\\infrastructure\\http\\x.ts')).toBe(true);
      expect(isInterceptorPath('src/app/infrastructure/api/data-notes.service.ts')).toBe(false);
    });

    it('flags any retry there, with no write in sight, because an interceptor sees every request', () => {
      expect(hasForbiddenRetry('src/app/application/session/x.interceptor.ts', GET_WITH_RETRY)).toBe(true);
      expect(hasForbiddenRetry('src/app/infrastructure/http/retry-helper.ts', GET_WITH_RETRY)).toBe(true);
      expect(hasForbiddenRetry('src/app/x.interceptor.ts', 'return next(request).pipe(retryWhen((e) => e));')).toBe(true);
      expect(hasForbiddenRetry('src/app/x.interceptor.ts', 'return next(request).pipe(repeat(2));')).toBe(true);
      expect(hasForbiddenRetry('src/app/x.interceptor.ts', 'return next(request).pipe(repeatWhen((n) => n));')).toBe(true);
    });

    it('flags a catchError that uses the caught observable there, also for a read', () => {
      expect(hasForbiddenRetry('src/app/x.interceptor.ts', 'return next(request).pipe(catchError((error, caught) => caught));')).toBe(true);
      expect(hasForbiddenRetry('src/app/x.interceptor.ts', 'return next(request).pipe(catchError((error) => throwError(() => error)));')).toBe(false);
    });

    it('flags a renamed import of an operator there even before it is called', () => {
      expect(hasForbiddenRetry('src/app/x.interceptor.ts', "import { retry as again } from 'rxjs';\nexport const y = 1;")).toBe(true);
      expect(hasForbiddenRetry('src/app/x.interceptor.ts', "import { map as convert } from 'rxjs';\nexport const y = 1;")).toBe(false);
    });

    it('accepts the same read with a retry outside these places, which is the difference between the two rules', () => {
      expect(hasForbiddenRetry('src/app/infrastructure/api/data-notes.service.ts', 'return this.http.get<X>(url).pipe(retry(3));')).toBe(false);
      expect(hasForbiddenRetry('src/app/x.interceptor.ts', 'return next(request);')).toBe(false);
    });

    it('has real interceptor files in the scan, so the strict branch is not idle', () => {
      const interceptors = relativeFiles.filter(isInterceptorPath);

      expect(interceptors).toEqual(
        expect.arrayContaining([
          'src/app/infrastructure/http/distill-request.interceptor.ts',
          'src/app/application/session/session-expired.interceptor.ts',
        ]),
      );
    });
  });

  it('scans the app', () => {
    expect(relativeFiles).toContain(KNOWN_FILE);
  });

  it('never puts a retry on a writing request', () => {
    const offenders = relativeFiles
      .filter((file) => hasForbiddenRetry(file, readFileSync(join(UI_ROOT, file), 'utf8')))
      .sort();

    expect(offenders, `${RULE}\n${offenders.join('\n')}`).toEqual([]);
  });
});
