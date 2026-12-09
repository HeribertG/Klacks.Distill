// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Builds the vault extension into dist/, the folder that is loaded unpacked in the browser: removes the old output, compiles src/ with
 * the TypeScript compiler (run as a child process of this Node, without a shell and without a bundler) and copies static/ (manifest,
 * translations, pages, and the icons drawn from the Distill logo) next to the compiled modules. Any failure ends the process with a
 * non-zero exit code.
 */
import { execFileSync } from 'node:child_process';
import { cpSync, rmSync } from 'node:fs';
import { createRequire } from 'node:module';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const PROJECT_ROOT = join(dirname(fileURLToPath(import.meta.url)), '..');
const OUTPUT_FOLDER = join(PROJECT_ROOT, 'dist');
const STATIC_FOLDER = join(PROJECT_ROOT, 'static');
const COMPILER_MODULE = 'typescript/bin/tsc';
const BUILD_PROJECT = 'tsconfig.build.json';

const compiler = createRequire(import.meta.url).resolve(COMPILER_MODULE);

rmSync(OUTPUT_FOLDER, { recursive: true, force: true });
execFileSync(process.execPath, [compiler, '-p', BUILD_PROJECT], { cwd: PROJECT_ROOT, stdio: 'inherit' });
cpSync(STATIC_FOLDER, OUTPUT_FOLDER, { recursive: true });
