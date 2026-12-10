// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Writes the licence texts of every third-party component that Distill ships into Klacks.Distill.Ui/src/assets/licences/:
 * web.txt (the npm packages of the web interface), server.txt (the .NET runtime and the NuGet packages of a release publish of the Api) and
 * helpers.txt (the Go modules linked into the linked-device helper programs, and the Go standard library: the programs under cmd/ of
 * Klacks.Distill.Helpers for Windows, Linux and macOS, and distill-sm of the module sm for Windows and Linux, each on amd64 and
 * arm64; every module names the programs that use it; for distill-sm also the Rust crates and the Rust standard library of
 * libsignal_ffi from sm/notices/rust-crates.json and the statically linked runtimes of the Windows builds from
 * sm/notices/native.json, whose files must match their SHA-256),
 * plus third-party-licences.json for the page "Licences of the components used": the same components per part, each
 * distinct licence text once with the components that use it. The helpers part also writes
 * Klacks.Distill.Helpers/sm/THIRD-PARTY-NOTICES.txt, the notices file shipped next to every distill-sm binary (only the
 * distill-sm versions of each module). Go licence and PATENTS files are read from every linked package folder up to the
 * module root; GO_UPSTREAM adds texts of code a module carries without its licence file.
 * Run it after a dependency change:
 * node scripts/generate-third-party-licences.mjs [--only web|server|helpers] [--helpers <path of Klacks.Distill.Helpers>]
 * --only rebuilds one part; the other parts are taken unchanged from the existing third-party-licences.json.
 * Needs node_modules in Klacks.Distill.Ui (npm ci) for web, the .NET SDK for server and Go for helpers. It stops when a
 * component has no licence text.
 */
import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, mkdtempSync, readdirSync, readFileSync, rmSync, writeFileSync, mkdirSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, relative, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';

const repoRoot = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const uiRoot = join(repoRoot, 'Klacks.Distill.Ui');
const apiRoot = join(repoRoot, 'Klacks.Distill.Api');
const upstreamDir = join(repoRoot, 'scripts', 'third-party-licences', 'upstream');
const outputDir = join(uiRoot, 'src', 'assets', 'licences');
const SEPARATOR = '-'.repeat(80);
const CATALOGUE_FILE = 'third-party-licences.json';
const LABEL_SEPARATOR = ', ';
const LICENCE_FILE = /^(licen[cs]e|copying)(\.(md|txt))?$/i;
const TARGET_SYSTEMS = ['windows', 'linux', 'darwin'];
const SIGNAL_TARGET_SYSTEMS = ['windows', 'linux'];
const TARGET_ARCHITECTURES = ['amd64', 'arm64'];
const NOTICE_FILE = /^(notice|third-party-notices)(\.(md|txt))?$/i;
const GO_NOTICE_FILE = /^(notice|third-party-notices|patents)(\.(md|txt))?$/i;
const SM_PROGRAM = 'distill-sm';
const SM_WINDOWS_ONLY = `${SM_PROGRAM} (Windows builds)`;
const SM_UPSTREAM_MODULE = 'go.mau.fi/mautrix-signal';
const SM_LIBSIGNAL = 'libsignal';
const SM_LINUX_ONLY = `${SM_PROGRAM} (Linux builds)`;
const SM_BUNDLED = {
  'boring-sys': 'BoringSSL (Apache-2.0 and others), fiat-crypto (Apache-2.0); see the texts',
  ring: 'BoringSSL-derived code (Apache-2.0), fiat-crypto (Apache-2.0), once_cell (MIT OR Apache-2.0); see the texts',
};
const SM_RUST_STD = 'Rust standard library';
const SM_REVIEWED_TEXTS = [
  'adler2', 'libcrux-hacl-rs', 'libcrux-hmac', 'libcrux-intrinsics', 'libcrux-ml-kem', 'libcrux-platform', 'libcrux-secrets',
  'libcrux-sha2', 'libcrux-sha3', 'libcrux-traits', 'libm', 'macro_rules_attribute', 'memchr', 'miniz_oxide', 'typenum', 'untrusted',
];
const GO_UPSTREAM = {
  'github.com/ncruces/go-sqlite3-wasm/v6': {
    version: 'v6.7.35401',
    file: 'ncruces_wasm2go.txt',
    sha256: 'f4709d183ffd1d51f95880829e2529c3f20e5bf7d5baabc4400dab16fa628a1e',
    note: 'The translated code also contains the minimal C library and the TLSF allocator of github.com/ncruces/wasm2go v0.4.22 '
      + '(libc-gen, MIT, below); the rest is SQLite with its extensions (public domain) and the own code of the module (MIT-0).',
  },
};
const SOURCE_URL = 'https://github.com/HeribertG/Klacks.Distill';

const NUGET_UPSTREAM = [
  ['DnsClient', 'MichaCo_DnsClient.NET.txt'],
  ['EFCore.NamingConventions', 'efcore_EFCore.NamingConventions.txt'],
  ['Fido2', 'passwordless-lib_fido2-net-lib.txt'],
  ['MailKit', 'jstedfast_MailKit.txt'],
  ['MimeKit', 'jstedfast_MimeKit.txt'],
  ['Microsoft.AspNetCore.', 'dotnet_aspnetcore.txt'],
  ['Microsoft.Bcl.', 'dotnet_runtime.txt'],
  ['System.Security.Cryptography.', 'dotnet_runtime.txt'],
  ['Microsoft.EntityFrameworkCore', 'dotnet_efcore.txt'],
  ['Microsoft.Extensions.AI', 'dotnet_extensions.txt'],
  ['Microsoft.IdentityModel.', 'AzureAD_azure-activedirectory-identitymodel-extensions-for-dotnet.txt'],
  ['System.IdentityModel.', 'AzureAD_azure-activedirectory-identitymodel-extensions-for-dotnet.txt'],
  ['ModelContextProtocol', 'modelcontextprotocol_csharp-sdk.txt'],
  ['Npgsql.EntityFrameworkCore.PostgreSQL', 'npgsql_efcore.pg.txt'],
  ['Npgsql', 'npgsql_npgsql.txt'],
  ['WTelegramClient', 'wiz0u_WTelegramClient.txt'],
];

const RUNTIME_NOTICE_PACKAGES = ['Microsoft.Bcl.Cryptography', 'Microsoft.AspNetCore.Authentication.JwtBearer'];

const NPM_UPSTREAM = { '@ngx-translate/core': { file: 'npm_ngx-translate_core.txt', licence: 'MIT' } };

const NOTICE_TEXTS = new Set();
const NOTICES_LABEL = 'Third-party notices';
const DOTNET_LIBRARY_LICENCE = '.NET Library License';

const markNotice = (text) => {
  NOTICE_TEXTS.add(text);
  return text;
};

function classify(rawText) {
  const text = rawText.replace(/\s+/g, ' ');
  if (/MICROSOFT SOFTWARE LICENSE TERMS/.test(text)) return DOTNET_LIBRARY_LICENCE;
  if (/SIL OPEN FONT LICENSE/i.test(text)) return 'OFL-1.1';
  if (/Permission to use, copy, modify, and distribute this software and its documentation for any purpose, without fee/i.test(text)) {
    return 'PostgreSQL';
  }
  if (/MIT No Attribution/i.test(text)) return 'MIT-0';
  if (/GNU AFFERO GENERAL PUBLIC LICENSE\s+Version 3/i.test(text)) return 'AGPL-3.0';
  if (/GNU GENERAL PUBLIC LICENSE\s+Version 3/i.test(text)) return 'GPL-3.0';
  if (/Mozilla Public License,? Version 2\.0/i.test(text)) return 'MPL-2.0';
  if (/Apache License,?\s+Version 2\.0/i.test(text)) return 'Apache-2.0';
  if (/Permission to use, copy, modify, and(\/or)? distribute this software for any purpose/i.test(text)) return 'ISC';
  if (/Permission is hereby granted, free of charge/i.test(text)) return 'MIT';
  if (/Redistribution and use in source and binary forms/i.test(text)) {
    return /Neither the name|names of its\s+contributors/i.test(text) ? 'BSD-3-Clause' : 'BSD-2-Clause';
  }
  throw new Error('Unknown licence text: ' + text.slice(0, 80));
}

const args = process.argv.slice(2);
const helpersArg = args.indexOf('--helpers');
const helpersRoot = helpersArg >= 0 ? resolve(args[helpersArg + 1])
  : [join(repoRoot, 'Klacks.Distill.Helpers'), resolve(repoRoot, '..', 'Klacks.Distill.Helpers')].find(existsSync);

const run = (file, fileArgs, cwd) => execFileSync(file, fileArgs, { cwd, encoding: 'utf8', maxBuffer: 64 * 1024 * 1024 });
const read = (path) => readFileSync(path, 'utf8').replace(/^﻿/, '').replace(/\r\n/g, '\n').trim();
const filesIn = (dir, pattern) => readdirSync(dir, { withFileTypes: true })
  .filter((entry) => entry.isFile() && pattern.test(entry.name)).map((entry) => join(dir, entry.name)).sort();

function entry({ name, version, licence, source, usedBy, texts }) {
  if (texts.length === 0) throw new Error(`No licence text for ${name} ${version}`);
  return { name, version, licence, source, usedBy, texts };
}

function asText({ name, version, licence, source, usedBy, texts }) {
  const head = [`Package: ${name}`, `Version: ${version}`, `License: ${licence}`];
  if (source) head.push(`Source: ${source}`);
  if (usedBy) head.push(`Used by: ${usedBy.join(LABEL_SEPARATOR)}`);
  return `${head.join('\n')}\n\n${texts.join(`\n\n${SEPARATOR.replace(/-/g, '.')}\n\n`)}\n\n${SEPARATOR}\n`;
}

function catalogue(sections) {
  const texts = [];
  const idOf = new Map();
  const declaredOf = new Map();
  const textIdOf = (text, licence, name) => {
    if (!idOf.has(text)) {
      idOf.set(text, texts.length);
      texts.push({ id: texts.length, licence: '', usedBy: [], text });
      declaredOf.set(text, new Set());
    }
    const known = texts[idOf.get(text)];
    if (!known.usedBy.includes(name)) known.usedBy.push(name);
    declaredOf.get(text).add(licence);
    return known.id;
  };
  const labelOf = (text) => {
    if (NOTICE_TEXTS.has(text)) return NOTICES_LABEL;
    const declared = [...declaredOf.get(text)];
    let recognised;
    try {
      recognised = classify(text);
    } catch {
      return declared.join(LABEL_SEPARATOR);
    }
    return recognised === DOTNET_LIBRARY_LICENCE || declared.length !== 1 ? recognised : declared[0];
  };
  const built = {
    sections: sections.map(({ key, entries }) => ({
      key,
      components: entries.map(({ name, version, licence, texts: own }) => ({
        name, version, licence, textIds: own.map((text) => textIdOf(text, licence, name)),
      })),
    })),
    texts,
  };
  texts.forEach((text) => {
    text.licence = labelOf(text.text);
  });
  return built;
}

function bundledPackages() {
  const buildDir = mkdtempSync(join(tmpdir(), 'distill-licences-'));
  try {
    run('node', [join(uiRoot, 'node_modules', '@angular', 'cli', 'bin', 'ng.js'), 'build', '--configuration', 'production',
      '--output-path', buildDir], uiRoot);
    const listed = read(join(buildDir, '3rdpartylicenses.txt')).match(/^Package: .+$/gm);
    if (!listed) throw new Error('The production build listed no bundled package');
    return listed.map((line) => line.slice('Package: '.length));
  } finally {
    rmSync(buildDir, { recursive: true, force: true });
  }
}

function webEntries() {
  const declared = Object.keys(JSON.parse(readFileSync(join(uiRoot, 'package.json'), 'utf8')).dependencies);
  const names = [...new Set([...bundledPackages(), ...declared])].sort((a, b) => a.localeCompare(b));
  return names.map((name) => {
    const dir = join(uiRoot, 'node_modules', ...name.split('/'));
    const manifest = JSON.parse(readFileSync(join(dir, 'package.json'), 'utf8'));
    const texts = filesIn(dir, LICENCE_FILE).map(read);
    const upstream = texts.length === 0 ? NPM_UPSTREAM[name] : undefined;
    if (upstream) texts.push(read(join(upstreamDir, upstream.file)));
    return entry({ name, version: manifest.version, licence: upstream?.licence ?? (typeof manifest.license === 'string' ? manifest.license : JSON.stringify(manifest.license ?? '')), source: manifest.homepage, texts });
  });
}

function runtimeEntry(publishDir, packageNames) {
  const config = JSON.parse(readFileSync(join(publishDir, 'Klacks.Distill.Api.runtimeconfig.json'), 'utf8'));
  const frameworks = config.runtimeOptions.frameworks;
  const missing = RUNTIME_NOTICE_PACKAGES.filter((name) => !packageNames.includes(name));
  if (missing.length > 0) throw new Error(`The runtime entry refers to third-party notices of packages that are not shipped: ${missing.join(', ')}`);
  return entry({
    name: `.NET runtime (${frameworks.map((framework) => framework.name).join(', ')})`,
    version: `${[...new Set(frameworks.map((framework) => framework.version))].join(', ')} or a later patch release`,
    licence: 'MIT (Linux and macOS builds); .NET Library License (Windows builds)',
    source: 'https://github.com/dotnet/core/blob/main/license-information.md',
    texts: [
      read(join(upstreamDir, 'dotnet_core.txt')),
      read(join(upstreamDir, 'dotnet_library_license_windows.txt')),
      markNotice(`Third-party notices of the runtime and of ASP.NET Core: the same as for ${RUNTIME_NOTICE_PACKAGES.join(' and ')}.`),
    ],
  });
}

function serverEntries() {
  const publishDir = mkdtempSync(join(tmpdir(), 'distill-licences-'));
  try {
    run('dotnet', ['publish', '-c', 'Release', '-o', publishDir, '-v', 'q', '--nologo'], apiRoot);
    const deps = JSON.parse(readFileSync(join(publishDir, 'Klacks.Distill.Api.deps.json'), 'utf8'));
    const packagesRoot = run('dotnet', ['nuget', 'locals', 'global-packages', '--list'], apiRoot).split(': ').slice(1).join(': ').trim();
    const notices = new Map();
    const shipped = Object.entries(deps.libraries).filter(([, library]) => library.type === 'package')
      .map(([key]) => key.split('/')).sort(([a], [b]) => a.localeCompare(b));
    const packages = shipped.map(([name, version]) => {
        const dir = join(packagesRoot, name.toLowerCase(), version.toLowerCase());
        const nuspec = read(join(dir, `${name.toLowerCase()}.nuspec`));
        const field = (tag) => nuspec.match(new RegExp(`<${tag}[^>]*>([^<]*)</${tag}>`))?.[1]?.trim();
        const texts = filesIn(dir, LICENCE_FILE).map(read);
        const upstream = NUGET_UPSTREAM.find(([prefix]) => name.startsWith(prefix));
        if (texts.length === 0 && upstream) texts.push(read(join(upstreamDir, upstream[1])));
        for (const noticePath of filesIn(dir, NOTICE_FILE)) {
          const notice = read(noticePath);
          const first = notices.get(notice);
          texts.push(markNotice(first ? `Third-party notices: the same as for ${first}.` : notice));
          if (!first) notices.set(notice, name);
        }
        return entry({ name, version, licence: field('license') ?? field('licenseUrl') ?? '', source: field('projectUrl'), texts });
      });
    return [runtimeEntry(publishDir, shipped.map(([name]) => name)), ...packages];
  } finally {
    rmSync(publishDir, { recursive: true, force: true });
  }
}

const sha256 = (text) => createHash('sha256').update(text, 'utf8').digest('hex');
const byCodeUnit = (a, b) => (a < b ? -1 : a > b ? 1 : 0);

function smRustEntries() {
  const crates = JSON.parse(readFileSync(join(helpersRoot, 'sm', 'notices', 'rust-crates.json'), 'utf8'));
  return crates.map(({ name, version, licence, source, targets, texts }) => {
    const bundled = SM_BUNDLED[name];
    const onlyFor = targets.every((triple) => triple.includes('windows')) ? SM_WINDOWS_ONLY
      : targets.every((triple) => triple.includes('linux')) ? SM_LINUX_ONLY : undefined;
    const declared = licence.split(/[\s()/]+/).map((id) => id.replace(/-(only|or-later)$|\+$/, ''));
    const unexpected = texts.map(({ text }) => { try { return classify(text); } catch { return 'unknown'; } })
      .filter((found) => !declared.includes(found));
    if (unexpected.length > 0 && !bundled && !SM_REVIEWED_TEXTS.includes(name) && name !== SM_LIBSIGNAL && name !== SM_RUST_STD) {
      throw new Error(`${name} ${version} carries ${[...new Set(unexpected)].join(', ')} texts beside ${licence}: add it to SM_BUNDLED or SM_REVIEWED_TEXTS`);
    }
    return entry({
      name,
      version,
      licence: bundled ? `${licence}; bundled code: ${bundled}` : licence,
      source,
      usedBy: onlyFor ? [onlyFor] : undefined,
      texts: texts.flatMap(({ text, note }) => (note ? [markNotice(note), text] : [text])),
    });
  });
}

function smNativeEntries() {
  const notices = join(helpersRoot, 'sm', 'notices');
  return JSON.parse(readFileSync(join(notices, 'native.json'), 'utf8')).map(({ name, version, licence, source, file, sha256: wanted }) => {
    if (sha256(readFileSync(join(notices, file), 'utf8')) !== wanted) throw new Error(`${file} does not match its SHA-256 in native.json`);
    return entry({ name, version, licence, source, usedBy: [SM_WINDOWS_ONLY], texts: [read(join(notices, file))] });
  });
}

function smNoticesFile(smGoEntries, rustEntries, nativeEntries) {
  const pins = new Map(readFileSync(join(helpersRoot, 'sm', 'scripts', 'pins.txt'), 'utf8').split(/\r?\n/)
    .filter((line) => line && !line.startsWith('#')).map((line) => line.split(/\s+/)));
  const sections = [
    ['Signal protocol libraries', [
      ...rustEntries.filter(({ name }) => name === SM_LIBSIGNAL),
      ...smGoEntries.filter(({ name }) => name === SM_UPSTREAM_MODULE),
    ]],
    ['Go standard library and Go modules', smGoEntries.filter(({ name }) => name !== SM_UPSTREAM_MODULE)],
    ['Rust crates and the Rust standard library (inside libsignal_ffi)', rustEntries.filter(({ name }) => name !== SM_LIBSIGNAL)],
    ['Runtimes linked statically into the Windows builds (llvm-mingw)', nativeEntries],
  ];
  const header = [
    'distill-sm: third-party notices',
    '',
    'distill-sm is part of Klacks Distill and is licensed under the GNU Affero General Public License v3.0 only (AGPL-3.0-only).',
    `Source code: ${SOURCE_URL} (folder Klacks.Distill.Helpers/sm); the commit of a build is named in its release notes.`,
    'The corresponding source also covers the dependencies pinned there: Klacks.Distill.Helpers/sm/go.mod and go.sum, and',
    `libsignal ${pins.get('libsignal_version')} at commit ${pins.get('libsignal_commit')} (https://github.com/signalapp/libsignal, AGPL-3.0-only,`,
    'its Cargo.lock pins the Rust crates) as named in Klacks.Distill.Helpers/sm/scripts/pins.txt.',
    `It links mautrix-signal at commit ${pins.get('mautrix_commit')} (https://github.com/mautrix/signal, AGPL-3.0-or-later).`,
    'Rust crates and runtimes marked "(Windows builds)" or "(Linux builds)" are linked only into those builds; every other entry is',
    'listed for all builds.',
    '',
    SEPARATOR,
    '',
  ].join('\n');
  const body = sections.map(([title, entries]) => `${title}\n${'='.repeat(title.length)}\n\n${entries.map(asText).join('\n')}`);
  writeFileSync(join(helpersRoot, 'sm', 'THIRD-PARTY-NOTICES.txt'), `${header}\n${body.join('\n')}`, 'utf8');
}

function goLicenceTexts(moduleDir, packageDirs, upstream, version) {
  const folders = new Set([moduleDir]);
  for (const packageDir of packageDirs) {
    for (let dir = packageDir; dir.startsWith(moduleDir) && dir !== moduleDir; dir = dirname(dir)) folders.add(dir);
  }
  const portable = (dir) => relative(moduleDir, dir).split(sep).join('/');
  const ordered = [moduleDir, ...[...folders].filter((dir) => dir !== moduleDir).sort((a, b) => byCodeUnit(portable(a), portable(b)))];
  const texts = ordered.flatMap((dir) => [
    ...filesIn(dir, LICENCE_FILE).map(read),
    ...filesIn(dir, GO_NOTICE_FILE).map(read).map(markNotice),
  ]);
  if (upstream) {
    const text = read(join(upstreamDir, upstream.file));
    if (version !== upstream.version || sha256(text) !== upstream.sha256) {
      throw new Error(`GO_UPSTREAM entry ${upstream.file} is for ${upstream.version}, the module is ${version}: check the note and the text again`);
    }
    texts.push(markNotice(upstream.note), text);
  }
  return texts;
}

function helperEntries() {
  if (!helpersRoot || !existsSync(join(helpersRoot, 'go.mod'))) throw new Error('Klacks.Distill.Helpers not found; pass --helpers <path>');
  const goRun = (goArgs, cwd, extra = {}) => execFileSync('go', goArgs,
    { cwd, encoding: 'utf8', env: { ...process.env, GOFLAGS: '-mod=readonly', ...extra }, maxBuffer: 64 * 1024 * 1024 });
  const ownModule = goRun(['list', '-m'], helpersRoot).trim();
  const builds = [
    { cwd: helpersRoot, cgo: '0', systems: TARGET_SYSTEMS, programs: readdirSync(join(helpersRoot, 'cmd'), { withFileTypes: true })
      .filter((dir) => dir.isDirectory()).map((dir) => dir.name).sort() },
    { cwd: join(helpersRoot, 'sm'), cgo: '1', systems: SIGNAL_TARGET_SYSTEMS, programs: [SM_PROGRAM] },
  ];
  const modules = new Map();
  for (const { cwd, cgo, systems, programs } of builds) {
    for (const program of programs) {
      for (const system of systems) {
        for (const architecture of TARGET_ARCHITECTURES) {
          goRun(['list', '-deps', '-f', '{{with .Module}}{{if not .Main}}{{.Path}} {{.Version}}{{end}}{{end}}\t{{.Dir}}', `./cmd/${program}`], cwd,
            { GOOS: system, GOARCH: architecture, CGO_ENABLED: cgo })
            .split('\n').map((line) => line.replace(/\r$/, '')).filter((line) => line && !line.startsWith('\t')).forEach((line) => {
              const [module, packageDir] = line.split('\t');
              const [path, version] = module.split(' ');
              if (path === ownModule) return;
              if (!modules.has(path)) modules.set(path, new Map());
              if (!modules.get(path).has(version)) modules.get(path).set(version, { cwd, programs: new Set(), packageDirs: new Set() });
              const used = modules.get(path).get(version);
              used.programs.add(program);
              if (packageDir) used.packageDirs.add(packageDir);
            });
        }
      }
    }
  }
  const allPrograms = [...new Set(builds.flatMap(({ programs }) => programs))].sort();
  const goRoot = goRun(['env', 'GOROOT'], helpersRoot).trim();
  const goVersion = goRun(['env', 'GOVERSION'], helpersRoot).trim();
  const standardLibrary = (programs) => entry({ name: 'Go standard library', version: goVersion, licence: 'BSD-3-Clause',
    source: 'https://go.dev', usedBy: programs,
    texts: [read(join(goRoot, 'LICENSE')), markNotice(read(join(goRoot, 'PATENTS')))] });
  const resolved = new Map();
  const versionTexts = (path, version, { cwd, packageDirs }) => {
    const key = `${path}@${version}`;
    if (!resolved.has(key)) {
      const { Dir, Version } = JSON.parse(goRun(['list', '-m', '-json', path], cwd));
      const texts = goLicenceTexts(Dir, packageDirs, GO_UPSTREAM[path], Version);
      if (texts.length === 0) throw new Error(`No licence text for ${path} ${Version}`);
      resolved.set(key, { version: Version, texts });
    }
    return resolved.get(key);
  };
  const goEntry = (path, keep) => {
    const versions = [...modules.get(path).entries()].sort(([a], [b]) => byCodeUnit(a, b))
      .filter(([, used]) => keep(used))
      .map(([version, used]) => ({ ...versionTexts(path, version, used), programs: [...used.programs].sort() }));
    if (versions.length === 0) return null;
    const single = versions.length === 1;
    return entry({
      name: path,
      version: versions.map(({ version }) => version).join(LABEL_SEPARATOR),
      licence: [...new Set(versions.map(({ texts }) => classify(texts[0])))].join(LABEL_SEPARATOR),
      source: `https://pkg.go.dev/${path}`,
      usedBy: single ? versions[0].programs : versions.map(({ version, programs }) => `${programs.join(LABEL_SEPARATOR)} (${version})`),
      texts: [...new Set(versions.flatMap(({ texts }) => texts))],
    });
  };
  const paths = [...modules.keys()].sort(byCodeUnit);
  const goEntries = [standardLibrary(allPrograms), ...paths.map((path) => goEntry(path, () => true))];
  const smGoEntries = [standardLibrary([SM_PROGRAM]), ...paths.map((path) => goEntry(path, ({ programs }) => programs.has(SM_PROGRAM)))
    .filter(Boolean)].map((smEntry) => ({ ...smEntry, usedBy: undefined }));
  const rustEntries = smRustEntries();
  const nativeEntries = smNativeEntries();
  smNoticesFile(smGoEntries, rustEntries, nativeEntries);
  return [...goEntries, ...rustEntries, ...nativeEntries];
}

function storedSections(rebuilt) {
  const stored = JSON.parse(readFileSync(join(outputDir, CATALOGUE_FILE), 'utf8'));
  const keptSections = stored.sections.filter(({ key }) => key !== rebuilt);
  keptSections.flatMap(({ components }) => components.flatMap(({ textIds }) => textIds)).map((id) => stored.texts[id])
    .filter(({ licence }) => licence === NOTICES_LABEL).forEach(({ text }) => NOTICE_TEXTS.add(text));
  return new Map(keptSections.map(({ key, components }) => [key, components.map(({ name, version, licence, textIds }) => ({
    name, version, licence, texts: textIds.map((id) => stored.texts[id].text),
  }))]));
}

const PARTS = [['web', webEntries], ['server', serverEntries], ['helpers', helperEntries]];
const onlyArg = args.indexOf('--only');
const only = onlyArg >= 0 ? args[onlyArg + 1] : undefined;
if (onlyArg >= 0 && !PARTS.some(([key]) => key === only)) throw new Error(`--only expects one of: ${PARTS.map(([key]) => key).join(', ')}`);
const kept = onlyArg >= 0 ? storedSections(only) : undefined;

mkdirSync(outputDir, { recursive: true });
const sections = [];
for (const [key, build] of PARTS) {
  if (kept && key !== only) {
    if (!kept.has(key)) throw new Error(`${CATALOGUE_FILE} has no part ${key}; run the generator without --only`);
    sections.push({ key, entries: kept.get(key) });
    continue;
  }
  const entries = build();
  writeFileSync(join(outputDir, `${key}.txt`), entries.map(asText).join('\n'), 'utf8');
  sections.push({ key, entries });
  console.log(`${key}.txt: ${entries.length} components`);
}
const page = catalogue(sections);
writeFileSync(join(outputDir, CATALOGUE_FILE), `${JSON.stringify(page, null, 1)}\n`, 'utf8');
console.log(`${CATALOGUE_FILE}: ${page.texts.length} distinct licence texts`);
