// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { settle, textOf } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { McpConnectInstructionsComponent } from './mcp-connect-instructions.component';

const ADDRESS = 'http://127.0.0.1:5080/mcp';
const CODE_LINE = `claude mcp add --transport http distill ${ADDRESS} --header 'Authorization: Bearer \${DISTILL_MCP_KEY}'`;
const DESKTOP_BLOCK = [
  '"distill": {',
  '  "command": "npx",',
  `  "args": ["mcp-remote", "${ADDRESS}", "--header", "Authorization:Bearer \${DISTILL_MCP}"],`,
  '  "env": { "DISTILL_MCP": "<your key>" }',
  '}',
].join('\n');

describe('McpConnectInstructionsComponent', () => {
  let fixture: ComponentFixture<McpConnectInstructionsComponent>;
  let host: HTMLElement;

  const open = async (language = 'en'): Promise<void> => {
    TestBed.configureTestingModule({ imports: [McpConnectInstructionsComponent], providers: [englishTranslation()] });
    useEnglish();
    if (language !== 'en') TestBed.inject(TranslateService).use(language);
    fixture = TestBed.createComponent(McpConnectInstructionsComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  afterEach(() => TestBed.resetTestingModule());

  it('names the local address of Distill', async () => {
    await open();

    expect(textOf(host.querySelector('#mcp-connect-address'))).toBe(ADDRESS);
  });

  it('shows the Claude Code line with the address and a placeholder, word for word', async () => {
    await open();

    expect(host.querySelector('#mcp-connect-code-command')?.textContent).toBe(CODE_LINE);
    expect(textOf(host.querySelector('#mcp-connect-code'))).toContain('environment variable named DISTILL_MCP_KEY, never into a file');
    expect(textOf(host.querySelector('#mcp-connect-code'))).toContain('the single quotes keep your shell from replacing the variable');
  });

  it('shows the Claude Desktop entry with mcp-remote, the address, the variable and a placeholder, word for word', async () => {
    await open();

    expect(host.querySelector('#mcp-connect-desktop-config')?.textContent).toBe(DESKTOP_BLOCK);
  });

  it('warns that the key stands in plain text in the file of Claude Desktop, and names the --allow-http way out', async () => {
    await open();

    expect(textOf(host.querySelector('#mcp-connect-desktop-plain-text'))).toContain('The key stands in plain text in that file.');
    expect(textOf(host.querySelector('#mcp-connect-desktop-allow-http'))).toContain('--allow-http');
  });

  it('warns never to use the project scope, which would put the line into a file that goes into git', async () => {
    await open();

    expect(textOf(host.querySelector('#mcp-connect-code-scope'))).toBe(
      'Never add --scope project: that stores the line in the file .mcp.json of a project, which usually goes into git.',
    );
  });

  it('says that ChatGPT and claude.ai cannot reach Distill yet and promises nothing', async () => {
    await open();

    expect(textOf(host.querySelector('#mcp-connect-others'))).toBe(
      'ChatGPT and claude.ai cannot reach Distill on this computer. This is not possible yet; it needs an internet mode, which does not exist yet.',
    );
  });

  it.each(['de', 'fr', 'it'])('keeps the address, the quoted header with the variable and the desktop lines in %s', async (language) => {
    await open(language);

    const code = host.querySelector('#mcp-connect-code-command')?.textContent ?? '';
    const desktop = host.querySelector('#mcp-connect-desktop-config')?.textContent ?? '';
    expect(code).toBe(CODE_LINE);
    expect(desktop).toContain(`"args": ["mcp-remote", "${ADDRESS}", "--header", "Authorization:Bearer \${DISTILL_MCP}"],`);
    expect(desktop).toContain('"env": { "DISTILL_MCP": "<');
  });

  it('has no command button: it only shows lines to type, with the name of a variable or a placeholder where the key goes', async () => {
    await open();

    expect(host.querySelectorAll('button:not(.explanation-toggle):not(.explanation-speak), a[href]').length).toBe(0);
    expect(host.innerHTML).not.toContain('distill_mcp_');
  });
});
