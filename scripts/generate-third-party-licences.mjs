// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Writes the licence texts of every third-party component that Distill ships into Klacks.Distill.Ui/src/assets/licences/:
 * web.txt (the npm packages of the web interface), server.txt (the .NET runtime and the NuGet packages of a release publish of the Api) and
 * helpers.txt (the Go modules linked into the linked-device helper programs for Windows, Linux and macOS, and the Go standard library).
 * Run it after a dependency change: node scripts/generate-third-party-licences.mjs [--helpers <path of Klacks.Distill.Helpers>]
 * Needs node_modules in Klacks.Distill.Ui (npm ci), the .NET SDK and Go. It stops when a component has no licence text.
 */
import { execFileSync } from 'node:child_process';
import { existsSync, mkdtempSync, readdirSync, readFileSync, rmSync, writeFileSync, mkdirSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const repoRoot = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const uiRoot = join(repoRoot, 'Klacks.Distill.Ui');
const apiRoot = join(repoRoot, 'Klacks.Distill.Api');
const upstreamDir = join(repoRoot, 'scripts', 'third-party-licences', 'upstream');
const outputDir = join(uiRoot, 'src', 'assets', 'licences');
const SEPARATOR = '-'.repeat(80);
const LICENCE_FILE = /^(licen[cs]e|copying)(\.(md|txt))?$/i;
const TARGET_SYSTEMS = ['windows', 'linux', 'darwin'];
const NOTICE_FILE = /^(notice|third-party-notices)(\.(md|txt))?$/i;

const NUGET_UPSTREAM = [
  ['EFCore.NamingConventions', 'efcore_EFCore.NamingConventions.txt'],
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

function classify(rawText) {
  const text = rawText.replace(/\s+/g, ' ');
  if (/MIT No Attribution/i.test(text)) return 'MIT-0';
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

function entry({ name, version, licence, source, texts }) {
  if (texts.length === 0) throw new Error(`No licence text for ${name} ${version}`);
  const head = [`Package: ${name}`, `Version: ${version}`, `License: ${licence}`];
  if (source) head.push(`Source: ${source}`);
  return `${head.join('\n')}\n\n${texts.join(`\n\n${SEPARATOR.replace(/-/g, '.')}\n\n`)}\n\n${SEPARATOR}\n`;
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
      `Third-party notices of the runtime and of ASP.NET Core: the same as for ${RUNTIME_NOTICE_PACKAGES.join(' and ')}.`,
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
          texts.push(first ? `Third-party notices: the same as for ${first}.` : notice);
          if (!first) notices.set(notice, name);
        }
        return entry({ name, version, licence: field('license') ?? field('licenseUrl') ?? '', source: field('projectUrl'), texts });
      });
    return [runtimeEntry(publishDir, shipped.map(([name]) => name)), ...packages];
  } finally {
    rmSync(publishDir, { recursive: true, force: true });
  }
}

function helperEntries() {
  if (!helpersRoot || !existsSync(join(helpersRoot, 'go.mod'))) throw new Error('Klacks.Distill.Helpers not found; pass --helpers <path>');
  const env = { ...process.env, GOFLAGS: '-mod=mod' };
  const goRun = (goArgs) => execFileSync('go', goArgs, { cwd: helpersRoot, encoding: 'utf8', env, maxBuffer: 64 * 1024 * 1024 });
  const modules = [...new Set(goRun(['list', '-deps', '-f', '{{with .Module}}{{if not .Main}}{{.Path}}{{end}}{{end}}', './cmd/...'])
    .split('\n').map((line) => line.trim()).filter(Boolean))].sort();
  const goRoot = goRun(['env', 'GOROOT']).trim();
  const goVersion = goRun(['env', 'GOVERSION']).trim();
  const standardLibrary = entry({ name: 'Go standard library', version: goVersion, licence: 'BSD-3-Clause', source: 'https://go.dev', texts: [read(join(goRoot, 'LICENSE'))] });
  return [standardLibrary, ...modules.map((path) => {
    const { Dir, Version } = JSON.parse(goRun(['list', '-m', '-json', path]));
    const texts = [...filesIn(Dir, LICENCE_FILE), ...filesIn(Dir, NOTICE_FILE)].map(read);
    if (texts.length === 0) throw new Error(`No licence text for ${path} ${Version}`);
    return entry({ name: path, version: Version, licence: classify(texts[0]), source: `https://pkg.go.dev/${path}`, texts });
  })];
}

mkdirSync(outputDir, { recursive: true });
for (const [file, build] of [['web.txt', webEntries], ['server.txt', serverEntries], ['helpers.txt', helperEntries]]) {
  const entries = build();
  writeFileSync(join(outputDir, file), entries.join('\n'), 'utf8');
  console.log(`${file}: ${entries.length} components`);
}
