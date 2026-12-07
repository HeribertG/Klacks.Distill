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
 * checkout. A crate published without any licence file takes its texts from the committed upstream store
 * (notices/rust-upstream.json, files under notices/rust-upstream/): each entry names the commit the crate was published from
 * (its .cargo_vcs_info.json must match) and the SHA-256 of every file; an entry that no crate uses any more is an error.
 * With --fetch-upstream, crates missing from the store are looked up on GitHub instead (repository from Cargo.toml, redirects
 * followed, licence files of the nearest folder on the path from the crate to the repository root, at the published commit),
 * written to the store and the manifest; a token in GH_TOKEN raises the API limit. Without it the script reads only local
 * files. Stops with a list when a crate has no licence text.
 * Build dependencies and proc macros run only at build time; they are listed anyway (a superset is safe for notices).
 * Usage: node rust-notices.mjs <libsignalDir> <out.json> [--fetch-upstream]
 * @param libsignalDir - checkout of libsignal at libsignal_commit of pins.txt; cargo runs there (its rust-toolchain picks Rust),
 *   with CARGO_HOME, RUSTUP_HOME and PATH taken from the environment; run `cargo fetch --locked` there first
 * @param out.json - output file, sorted by name and version, deterministic
 */
import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { mkdirSync, readdirSync, readFileSync, statSync, writeFileSync } from 'node:fs';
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
const scriptDir = dirname(fileURLToPath(import.meta.url));
const pinsFile = join(scriptDir, 'pins.txt');
const noticesDir = join(scriptDir, '..', 'notices');
const upstreamManifest = join(noticesDir, 'rust-upstream.json');
const upstreamStore = join(noticesDir, 'rust-upstream');
const VCS_INFO = '.cargo_vcs_info.json';
const GITHUB_REPO = /^https:\/\/github\.com\/([^/]+)\/([^/#?]+?)(?:\.git)?\/?$/;
const GITHUB_API = 'https://api.github.com';
const GITHUB_RAW = 'https://raw.githubusercontent.com';
const FETCH_FLAG = '--fetch-upstream';
const LICENCE_MARKERS = {
  'Apache-2.0': 'Apache License',
  MIT: 'Permission is hereby granted, free of charge',
  'MPL-2.0': 'Mozilla Public License',
  'AGPL-3.0-only': 'GNU AFFERO GENERAL PUBLIC LICENSE',
  'BSD-3-Clause': 'Redistribution and use in source and binary forms',
};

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

const sha256 = (text) => createHash('sha256').update(text, 'utf8').digest('hex');

function vcsCommit(crateDir) {
  const file = join(crateDir, VCS_INFO);
  if (!isFile(file)) return null;
  const info = JSON.parse(readFileSync(file, 'utf8'));
  return info.git?.sha1 ? { commit: info.git.sha1, path: info.path_in_vcs ?? '' } : null;
}

function readManifest() {
  return isFile(upstreamManifest) ? JSON.parse(readFileSync(upstreamManifest, 'utf8')) : [];
}

function storePath(file) {
  const [, owner, repo] = GITHUB_REPO.exec(file.repository);
  return join(upstreamStore, owner, repo, file.commit, ...file.path.split('/'));
}

function upstreamTexts(entry, crateDir) {
  const vcs = vcsCommit(crateDir);
  if (!vcs || vcs.commit !== entry.vcsCommit) {
    throw new Error(`${entry.name} ${entry.version}: published from ${vcs?.commit ?? 'unknown'}, rust-upstream.json says ${entry.vcsCommit}`);
  }
  return entry.files.map((file) => {
    const text = readText(storePath(file));
    if (sha256(text) !== file.sha256) throw new Error(`${entry.name} ${entry.version}: ${file.path} does not match its SHA-256`);
    const [, owner, repo] = GITHUB_REPO.exec(file.repository);
    return { path: `upstream:${owner}/${repo}@${file.commit.slice(0, 12)}/${file.path}`, text, ...(file.note ? { note: file.note } : {}) };
  });
}

async function github(path) {
  const headers = { Accept: 'application/vnd.github+json' };
  if (process.env.GH_TOKEN) headers.Authorization = `Bearer ${process.env.GH_TOKEN}`;
  const response = await fetch(`${GITHUB_API}${path}`, { headers, redirect: 'follow' });
  if (!response.ok) throw new Error(`GitHub ${path}: ${response.status}`);
  return response.json();
}

async function fetchUpstream(pkg, crateDir) {
  const vcs = vcsCommit(crateDir);
  const match = GITHUB_REPO.exec(pkg.repository ?? '');
  if (!vcs || !match) return null;
  const repo = await github(`/repos/${match[1]}/${match[2]}`);
  const tree = await github(`/repos/${repo.full_name}/git/trees/${vcs.commit}?recursive=1`);
  if (tree.truncated) throw new Error(`${repo.full_name}@${vcs.commit}: tree truncated`);
  const blobs = tree.tree.filter((t) => t.type === 'blob').map((t) => t.path);
  const parts = vcs.path ? vcs.path.split('/') : [];
  for (let depth = parts.length; depth >= 0; depth--) {
    const folder = parts.slice(0, depth).join('/');
    const prefix = folder ? `${folder}/` : '';
    const names = blobs
      .filter((b) => b.startsWith(prefix) && !b.slice(prefix.length).includes('/'))
      .filter((b) => { const name = b.slice(prefix.length); return LICENCE_FILE.test(name) && !CODE_FILE.test(name); })
      .sort(compare);
    if (names.length === 0) continue;
    const repository = `https://github.com/${repo.full_name}`;
    const fetched = [];
    for (const path of names) {
      const response = await fetch(`${GITHUB_RAW}/${repo.full_name}/${vcs.commit}/${path}`);
      if (!response.ok) throw new Error(`${repository} ${path}: ${response.status}`);
      fetched.push({ file: { repository, commit: vcs.commit, path }, raw: await response.text() });
    }
    const declared = (pkg.license ?? '').split(/[\s()/]+/).filter((id) => id && !['OR', 'AND', 'WITH'].includes(id));
    const uncovered = declared.filter((id) => !fetched.some((f) => f.raw.includes(LICENCE_MARKERS[id] ?? id)));
    if (declared.length === 0 || uncovered.length > 0) {
      console.error(`${pkg.name} ${pkg.version}: ${repository}/${prefix} has no text for ${uncovered.join(', ') || 'an undeclared licence'}`);
      return null;
    }
    const files = [];
    for (const { file, raw } of fetched) {
      mkdirSync(dirname(storePath(file)), { recursive: true });
      writeFileSync(storePath(file), raw);
      files.push({ ...file, sha256: sha256(readText(storePath(file))) });
    }
    return { name: pkg.name, version: pkg.version, vcsCommit: vcs.commit, files };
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

async function main() {
  const args = process.argv.slice(2);
  const fetchMode = args.includes(FETCH_FLAG);
  const [libsignalArg, outArg] = args.filter((a) => a !== FETCH_FLAG);
  if (!libsignalArg || !outArg) {
    console.error(`usage: node rust-notices.mjs <libsignalDir> <out.json> [${FETCH_FLAG}]`);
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

  const manifest = readManifest();
  const upstream = new Map(manifest.map((e) => [`${e.name}@${e.version}`, e]));
  const usedUpstream = new Set();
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
    const key = `${pkg.name}@${pkg.version}`;
    if (texts.length === 0 && !upstream.has(key) && fetchMode) {
      const fetched = await fetchUpstream(pkg, crateDir);
      if (fetched) {
        manifest.push(fetched);
        upstream.set(key, fetched);
      }
    }
    if (texts.length === 0 && upstream.has(key)) {
      texts = upstreamTexts(upstream.get(key), crateDir);
      usedUpstream.add(key);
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

  if (fetchMode) {
    manifest.sort((a, b) => compare(a.name, b.name) || compare(a.version, b.version));
    writeFileSync(upstreamManifest, `${JSON.stringify(manifest, null, 1)}\n`);
  }
  if (missing.length > 0) {
    console.error(`crates without a licence text (${missing.length}):\n  ${missing.sort(compare).join('\n  ')}`);
    process.exit(1);
  }
  const unused = [...upstream.keys()].filter((key) => !usedUpstream.has(key));
  if (unused.length > 0) {
    console.error(`rust-upstream.json entries no crate needs any more: ${unused.sort(compare).join(', ')}`);
    process.exit(1);
  }

  entries.sort((a, b) => compare(a.name, b.name) || compare(a.version, b.version));
  writeFileSync(outArg, `${JSON.stringify(entries, null, 1)}\n`);
  console.log(`${entries.length} entries written to ${outArg}`);
}

await main();
