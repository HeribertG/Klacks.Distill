// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Writes the licence notices of the Rust code linked into libsignal_ffi (and so into distill-sm) as a plain JSON data file:
 * the Rust standard library of the pinned toolchain (its COPYRIGHT-library.html as text) and every crate that
 * `cargo tree -p libsignal-ffi -e normal,no-proc-macro --target <triple> --locked --offline` lists for one of the four target
 * triples of build-linux.sh and build-windows.ps1 (features resolved as for `cargo build -p libsignal-ffi`; `cargo metadata`
 * alone would unify features over the whole workspace and pull in the Java and Node bindings; build dependencies and proc macros
 * are left out, they run at build time and are not linked, and they would resolve for the host). Licence, repository and
 * directory of each crate come from `cargo metadata`; the union is written. The packages of the libsignal workspace itself become
 * one entry "libsignal" (each must declare AGPL-3.0-only; the LICENSE at its root); every entry lists the target triples it is
 * linked for (field targets, in the order of TRIPLES); every other crate carries the licence files
 * of its directory and of its subfolders up to depth 5 (vendored C sources such as BoringSSL and its fiat code in boring-sys;
 * test-only third-party folders are skipped), with paths relative to the crate. Git crates without such a file fall back to the
 * root of their checkout. A crate published without any licence file takes its texts from the committed upstream store
 * (notices/rust-upstream.json, files under notices/rust-upstream/): each entry names the commit the crate was published from
 * (its .cargo_vcs_info.json must match; every file must come from that commit unless it carries a note saying where it is from)
 * and the SHA-256 of every file; an entry that no crate uses any more is an error.
 * With --fetch-upstream, crates missing from the store are looked up on GitHub instead (repository from Cargo.toml, redirects
 * followed, licence files of the nearest folder on the path from the crate to the repository root, at the published commit),
 * written to the store and the manifest; a token in GH_TOKEN raises the API limit. Without it the script reads only local
 * files. --verify-upstream fetches every stored file again and compares it (monthly bump, docs/bump.md); it writes nothing.
 * Stops with a list when a crate has no licence text.
 * Usage: node rust-notices.mjs <libsignalDir> <out.json> [--fetch-upstream]
 *        node rust-notices.mjs --verify-upstream
 * @param libsignalDir - checkout of libsignal at libsignal_commit of pins.txt; cargo runs there (its rust-toolchain picks Rust),
 *   with CARGO_HOME, RUSTUP_HOME and PATH taken from the environment; run `cargo fetch --locked` (no target) there first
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
const MAX_DEPTH = 5;
const SKIPPED_DIRS = new Set(['.git', 'googletest', 'benchmark', 'wycheproof_testvectors']);
const RUST_STD_NAME = 'Rust standard library';
const RUST_STD_LICENCE = 'MIT OR Apache-2.0 (with the notices of the file)';
const RUST_STD_COPYRIGHT = ['share', 'doc', 'rust', 'COPYRIGHT-library.html'];
const COMMIT = /^[0-9a-f]{40}$/;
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
const VERIFY_FLAG = '--verify-upstream';
const PERMISSIVE_GRANT = 'Permission to use, copy, modify, and/or distribute this software for any purpose';
const LICENCE_MARKERS = {
  'Apache-2.0': 'TERMS AND CONDITIONS FOR USE, REPRODUCTION, AND DISTRIBUTION',
  MIT: 'Permission is hereby granted, free of charge',
  'MPL-2.0': '"Covered Software" means',
  'AGPL-3.0-only': 'GNU AFFERO GENERAL PUBLIC LICENSE',
  'BSD-2-Clause': 'Redistribution and use in source and binary forms',
  'BSD-3-Clause': 'Neither the name',
  ISC: PERMISSIVE_GRANT,
  '0BSD': PERMISSIVE_GRANT,
  Zlib: 'This notice may not be removed or altered from any source distribution',
  Unlicense: 'This is free and unencumbered software released into the public domain',
  'LLVM-exception': 'LLVM Exceptions to the Apache 2.0 License',
};
const HTML_ENTITIES = { amp: '&', lt: '<', gt: '>', quot: '"', apos: "'", nbsp: ' ' };

const compare = (a, b) => (a < b ? -1 : a > b ? 1 : 0);

function pin(name) {
  const line = readFileSync(pinsFile, 'utf8').split(/\r?\n/).find((l) => l.split(/\s+/)[0] === name);
  if (!line) throw new Error(`no pin ${name} in pins.txt`);
  return line.split(/\s+/)[1];
}

function readText(file) {
  return readFileSync(file, 'utf8').replace(/^\uFEFF/, '').replace(/\r\n/g, '\n').trim();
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

function repoOf(repository) {
  const match = GITHUB_REPO.exec(repository ?? '');
  if (!match || [match[1], match[2]].some((part) => part === '.' || part === '..')) {
    throw new Error(`not a GitHub repository URL: ${repository}`);
  }
  return { owner: match[1], repo: match[2] };
}

function storePath(file) {
  const { owner, repo } = repoOf(file.repository);
  const segments = file.path.split('/');
  if (!COMMIT.test(file.commit) || segments.some((part) => part === '' || part === '.' || part === '..')) {
    throw new Error(`invalid store file ${file.repository} ${file.commit} ${file.path}`);
  }
  const path = resolve(upstreamStore, owner, repo, file.commit, ...segments);
  if (!path.startsWith(resolve(upstreamStore) + sep)) throw new Error(`store path outside the store: ${file.path}`);
  return path;
}

function htmlToText(html) {
  return html
    .replace(/<(head|script|style)\b[^>]*>[\s\S]*?<\/\1>/gi, '')
    .replace(/<br\s*\/?>/gi, '\n')
    .replace(/<\/(td|th)>/gi, '\t')
    .replace(/<\/(p|div|li|h[1-6]|pre|tr|dt|dd|ul|ol|table)>/gi, '\n')
    .replace(/<[^>]*>/g, '')
    .replace(/\t+\n/g, '\n')
    .replace(/&(#x[0-9a-f]+|#[0-9]+|[a-z]+);/gi, (all, code) => {
      if (code[0] !== '#') return HTML_ENTITIES[code.toLowerCase()] ?? all;
      return String.fromCodePoint(code[1].toLowerCase() === 'x' ? parseInt(code.slice(2), 16) : parseInt(code.slice(1), 10));
    })
    .split('\n')
    .map((line) => line.replace(/\s+$/, ''))
    .join('\n')
    .replace(/\n{3,}/g, '\n\n')
    .trim();
}

function rustStdEntry(libsignalDir) {
  const run = (args) => execFileSync('rustc', args, { cwd: libsignalDir, encoding: 'utf8' }).trim();
  const version = run(['--version']).split(' ')[1];
  const wanted = pin('rust_version');
  if (version !== wanted) throw new Error(`rustc in ${libsignalDir} is ${version}, pins.txt says rust_version ${wanted}`);
  const file = join(run(['--print', 'sysroot']), ...RUST_STD_COPYRIGHT);
  return {
    name: RUST_STD_NAME,
    version,
    licence: RUST_STD_LICENCE,
    source: 'https://github.com/rust-lang/rust',
    targets: TRIPLES,
    texts: [{ path: `rust-toolchain:${RUST_STD_COPYRIGHT.join('/')}`, text: htmlToText(readFileSync(file, 'utf8')) }],
  };
}

function upstreamTexts(entry, crateDir) {
  const vcs = vcsCommit(crateDir);
  if (!vcs || vcs.commit !== entry.vcsCommit) {
    throw new Error(`${entry.name} ${entry.version}: published from ${vcs?.commit ?? 'unknown'}, rust-upstream.json says ${entry.vcsCommit}`);
  }
  return entry.files.map((file) => {
    if (file.commit !== entry.vcsCommit && !file.note) {
      throw new Error(`${entry.name} ${entry.version}: ${file.path} is from ${file.commit}, not from the published commit, and has no note`);
    }
    const text = readText(storePath(file));
    if (sha256(text) !== file.sha256) throw new Error(`${entry.name} ${entry.version}: ${file.path} does not match its SHA-256`);
    const { owner, repo } = repoOf(file.repository);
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
  if (!vcs || !COMMIT.test(vcs.commit) || !GITHUB_REPO.test(pkg.repository ?? '')) return null;
  const declared = (pkg.license ?? '').split(/[\s()/]+/).filter((id) => id && !['OR', 'AND', 'WITH'].includes(id));
  const unknown = declared.filter((id) => !LICENCE_MARKERS[id]);
  if (declared.length === 0 || unknown.length > 0) {
    console.error(`${pkg.name} ${pkg.version}: no marker for licence ${unknown.join(', ') || '(none declared)'}; add the texts by hand`);
    return null;
  }
  const { owner, repo: name } = repoOf(pkg.repository);
  const repo = await github(`/repos/${owner}/${name}`);
  const tree = await github(`/repos/${repo.full_name}/git/trees/${vcs.commit}?recursive=1`);
  if (tree.truncated) throw new Error(`${repo.full_name}@${vcs.commit}: tree truncated`);
  const blobIds = new Map(tree.tree.filter((t) => t.type === 'blob').map((t) => [t.path, t.sha]));
  const blobs = [...blobIds.keys()];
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
      fetched.push({ file: { repository, commit: vcs.commit, path, blob: blobIds.get(path) }, raw: await response.text() });
    }
    const uncovered = declared.filter((id) => !fetched.some((f) => f.raw.includes(LICENCE_MARKERS[id])));
    if (uncovered.length > 0) {
      console.error(`${pkg.name} ${pkg.version}: ${repository}/${prefix} has no text for ${uncovered.join(', ')}`);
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

async function verifyUpstream() {
  const failed = [];
  const seen = new Set();
  for (const entry of readManifest()) {
    for (const file of entry.files) {
      const key = `${file.repository}@${file.commit}/${file.path}`;
      if (seen.has(key)) continue;
      seen.add(key);
      const { owner, repo } = repoOf(file.repository);
      const response = await fetch(`${GITHUB_RAW}/${owner}/${repo}/${file.commit}/${file.path}`);
      const raw = response.ok ? await response.arrayBuffer() : null;
      const text = raw === null ? null : new TextDecoder().decode(raw).replace(/^\uFEFF/, '').replace(/\r\n/g, '\n').trim();
      const blob = raw === null ? null : createHash('sha1').update(`blob ${raw.byteLength}\0`).update(Buffer.from(raw)).digest('hex');
      const ok = text !== null && sha256(text) === file.sha256 && sha256(readText(storePath(file))) === file.sha256
        && (!file.blob || blob === file.blob);
      console.log(`${ok ? 'ok    ' : 'FAILED'} ${key}${file.blob ? '' : ' (no blob id stored)'}`);
      if (!ok) failed.push(key);
    }
  }
  if (failed.length > 0) process.exit(1);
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
    'tree', '-p', ROOT_PACKAGE, '-e', 'normal,no-proc-macro', '--target', triple, '--locked', '--offline', '--prefix', 'none',
    '--format', '{p}',
  ]).split('\n');
  return lines
    .map((line) => line.trim().split(' '))
    .filter((parts) => parts.length >= 2 && parts[1].startsWith('v'))
    .map(([name, version]) => `${name}@${version.slice(1)}`);
}

async function main() {
  const args = process.argv.slice(2);
  if (args.includes(VERIFY_FLAG)) {
    if (args.length !== 1) throw new Error(`${VERIFY_FLAG} takes no other argument`);
    await verifyUpstream();
    return;
  }
  const fetchMode = args.includes(FETCH_FLAG);
  const [libsignalArg, outArg] = args.filter((a) => a !== FETCH_FLAG);
  if (!libsignalArg || !outArg) {
    console.error(`usage: node rust-notices.mjs <libsignalDir> <out.json> [${FETCH_FLAG}]`);
    process.exit(2);
  }
  const libsignalDir = resolve(libsignalArg);
  const meta = JSON.parse(cargo(libsignalDir, ['metadata', '--format-version', '1', '--locked', '--offline']));
  const byKey = new Map();
  for (const pkg of meta.packages) {
    const key = `${pkg.name}@${pkg.version}`;
    byKey.set(key, byKey.has(key) ? null : pkg);
  }
  const packages = new Map();
  const targetsOf = new Map();
  for (const triple of TRIPLES) {
    for (const key of linkedCrates(libsignalDir, triple)) {
      const pkg = byKey.get(key);
      if (!pkg) throw new Error(`${key} from cargo tree is ${pkg === null ? 'ambiguous' : 'missing'} in cargo metadata`);
      packages.set(key, pkg);
      if (!targetsOf.has(key)) targetsOf.set(key, []);
      if (!targetsOf.get(key).includes(triple)) targetsOf.get(key).push(triple);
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
      if (pkg.license !== LIBSIGNAL_LICENCE) throw new Error(`libsignal workspace member ${pkg.name} declares ${pkg.license}`);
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
      targets: targetsOf.get(key),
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
    targets: TRIPLES,
    texts: textsOf(libsignalDir, [join(libsignalDir, LIBSIGNAL_LICENCE_FILE)]),
  });
  entries.push(rustStdEntry(libsignalDir));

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
