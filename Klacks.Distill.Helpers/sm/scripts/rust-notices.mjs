// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Writes the licence notices of every Rust crate that can be linked into libsignal_ffi (and so into distill-sm) as a plain JSON
 * data file: for each of the four target triples of build-linux.sh and build-windows.ps1 it lists the normal and build
 * dependencies of libsignal-ffi with `cargo tree -p libsignal-ffi -e normal,build --target <triple> --locked` (features resolved
 * as for `cargo build -p libsignal-ffi`; `cargo metadata` alone would unify features over the whole workspace and pull in the
 * Java and Node bindings) and takes licence, repository and directory of each crate from `cargo metadata`; the union is written.
 * The packages of the libsignal workspace itself become one entry "libsignal" (AGPL-3.0-only, the LICENSE at its root); every
 * other crate carries the licence files of its directory and of its subfolders up to depth 3 (vendored C sources such as
 * BoringSSL in boring-sys), with paths relative to the crate. Git crates without such a file fall back to the root of their
 * checkout. Stops with a list when a crate has no licence text.
 * Build dependencies and proc macros run only at build time; they are listed anyway (a superset is safe for notices).
 * Usage: node rust-notices.mjs <libsignalDir> <out.json>
 * @param libsignalDir - checkout of libsignal at libsignal_commit of pins.txt; cargo runs there (its rust-toolchain picks Rust),
 *   with CARGO_HOME, RUSTUP_HOME and PATH taken from the environment; run `cargo fetch --locked` there first
 * @param out.json - output file, sorted by name and version, deterministic
 */
import { execFileSync } from 'node:child_process';
import { readdirSync, readFileSync, statSync, writeFileSync } from 'node:fs';
import { dirname, join, relative, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';

const TRIPLES = [
  'x86_64-unknown-linux-gnu',
  'aarch64-unknown-linux-gnu',
  'x86_64-pc-windows-gnullvm',
  'aarch64-pc-windows-gnullvm',
];
const ROOT_PACKAGE = 'libsignal-ffi';
const LIBSIGNAL_NAME = 'libsignal';
const LIBSIGNAL_LICENCE = 'AGPL-3.0-only';
const LIBSIGNAL_LICENCE_FILE = 'LICENSE';
const LICENCE_FILE = /^(licen[cs]e|unlicense|copying|notice)([-_.].*)?$/i;
const CODE_FILE = /\.(rs|c|cc|cpp|h|hpp|py|go|js|ts|java|kt|swift|sh|toml|json|ya?ml|html)$/i;
const MAX_DEPTH = 3;
const SKIPPED_DIRS = new Set(['.git']);
const CRATES_IO = 'https://crates.io/crates/';
const GIT_PREFIX = 'git+';
const pinsFile = join(dirname(fileURLToPath(import.meta.url)), 'pins.txt');

const compare = (a, b) => (a < b ? -1 : a > b ? 1 : 0);

function pin(name) {
  const line = readFileSync(pinsFile, 'utf8').split(/\r?\n/).find((l) => l.split(/\s+/)[0] === name);
  if (!line) throw new Error(`no pin ${name} in pins.txt`);
  return line.split(/\s+/)[1];
}

function readText(file) {
  return readFileSync(file, 'utf8').replace(/^﻿/, '').replace(/\r\n/g, '\n').trim();
}

function isFile(path) {
  try {
    return statSync(path).isFile();
  } catch {
    return false;
  }
}

function isDir(path) {
  try {
    return statSync(path).isDirectory();
  } catch {
    return false;
  }
}

function licenceFiles(dir, depth = 0) {
  const found = [];
  const names = readdirSync(dir).sort(compare);
  for (const name of names) {
    const path = join(dir, name);
    if (LICENCE_FILE.test(name) && !CODE_FILE.test(name) && isFile(path)) found.push(path);
  }
  if (depth < MAX_DEPTH) {
    for (const name of names) {
      const path = join(dir, name);
      if (!SKIPPED_DIRS.has(name) && isDir(path)) found.push(...licenceFiles(path, depth + 1));
    }
  }
  return found;
}

function textsOf(base, files) {
  return files
    .map((file) => ({ path: relative(base, file).split(sep).join('/'), text: readText(file) }))
    .filter((t) => t.text.length > 0);
}

function sourceOf(pkg) {
  if (pkg.source?.startsWith(GIT_PREFIX)) return pkg.source.slice(GIT_PREFIX.length).replace(/[?#].*$/, '');
  return pkg.repository ?? `${CRATES_IO}${pkg.name}`;
}

function gitCheckoutRoot(dir) {
  let current = dir;
  while (current !== dirname(current)) {
    if (isDir(join(current, '.git')) || isFile(join(current, '.git')) || isFile(join(current, '.cargo-ok'))) return current;
    current = dirname(current);
  }
  return null;
}

function cargo(libsignalDir, args) {
  return execFileSync('cargo', args, {
    cwd: libsignalDir,
    encoding: 'utf8',
    maxBuffer: 1 << 30,
    stdio: ['ignore', 'pipe', 'inherit'],
  });
}

function linkedCrates(libsignalDir, triple) {
  const lines = cargo(libsignalDir, [
    'tree', '-p', ROOT_PACKAGE, '-e', 'normal,build', '--target', triple, '--locked', '--prefix', 'none', '--format', '{p}',
  ]).split('\n');
  return lines
    .map((line) => line.trim().split(' '))
    .filter((parts) => parts.length >= 2 && parts[1].startsWith('v'))
    .map(([name, version]) => `${name}@${version.slice(1)}`);
}

function main() {
  const [libsignalArg, outArg] = process.argv.slice(2);
  if (!libsignalArg || !outArg) {
    console.error('usage: node rust-notices.mjs <libsignalDir> <out.json>');
    process.exit(2);
  }
  const libsignalDir = resolve(libsignalArg);
  const meta = JSON.parse(cargo(libsignalDir, ['metadata', '--format-version', '1', '--locked']));
  const byKey = new Map();
  for (const pkg of meta.packages) {
    const key = `${pkg.name}@${pkg.version}`;
    byKey.set(key, byKey.has(key) ? null : pkg);
  }
  const packages = new Map();
  for (const triple of TRIPLES) {
    for (const key of linkedCrates(libsignalDir, triple)) {
      const pkg = byKey.get(key);
      if (!pkg) throw new Error(`${key} from cargo tree is ${pkg === null ? 'ambiguous' : 'missing'} in cargo metadata`);
      packages.set(key, pkg);
    }
  }

  const entries = [];
  const missing = [];
  let ffiVersion = null;
  for (const pkg of packages.values()) {
    const crateDir = dirname(pkg.manifest_path);
    const inLibsignal = pkg.source === null && !relative(libsignalDir, crateDir).startsWith('..');
    if (inLibsignal) {
      if (pkg.name === ROOT_PACKAGE) ffiVersion = pkg.version;
      continue;
    }
    let texts = textsOf(crateDir, licenceFiles(crateDir));
    if (texts.length === 0 && pkg.source?.startsWith(GIT_PREFIX)) {
      const checkout = gitCheckoutRoot(crateDir);
      if (checkout && checkout !== crateDir) {
        const rootFiles = readdirSync(checkout)
          .sort(compare)
          .map((name) => join(checkout, name))
          .filter((path) => LICENCE_FILE.test(path.slice(checkout.length + 1)) && isFile(path));
        texts = textsOf(checkout, rootFiles);
      }
    }
    if (texts.length === 0) {
      missing.push(`${pkg.name} ${pkg.version} (${pkg.license ?? pkg.license_file ?? 'no licence field'})`);
      continue;
    }
    entries.push({
      name: pkg.name,
      version: pkg.version,
      licence: pkg.license ?? pkg.license_file ?? '',
      source: sourceOf(pkg),
      texts,
    });
  }

  const wanted = pin('libsignal_version').replace(/^v/, '');
  if (ffiVersion !== wanted) throw new Error(`${ROOT_PACKAGE} is ${ffiVersion}, pins.txt says libsignal_version v${wanted}`);
  entries.push({
    name: LIBSIGNAL_NAME,
    version: ffiVersion,
    licence: LIBSIGNAL_LICENCE,
    source: 'https://github.com/signalapp/libsignal',
    texts: textsOf(libsignalDir, [join(libsignalDir, LIBSIGNAL_LICENCE_FILE)]),
  });

  if (missing.length > 0) {
    console.error(`crates without a licence text (${missing.length}):\n  ${missing.sort(compare).join('\n  ')}`);
    process.exit(1);
  }

  entries.sort((a, b) => compare(a.name, b.name) || compare(a.version, b.version));
  writeFileSync(outArg, `${JSON.stringify(entries, null, 1)}\n`);
  console.log(`${entries.length} entries written to ${outArg}`);
}

main();
