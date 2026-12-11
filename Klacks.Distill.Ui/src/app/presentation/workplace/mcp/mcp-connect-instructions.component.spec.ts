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
  let clipboard: { writeText: ReturnType<typeof vi.fn> };

  const open = async (options: { language?: string; internetMode?: boolean } = {}): Promise<void> => {
    TestBed.configureTestingModule({ imports: [McpConnectInstructionsComponent], providers: [englishTranslation()] });
    useEnglish();
    if (options.language && options.language !== 'en') TestBed.inject(TranslateService).use(options.language);
    fixture = TestBed.createComponent(McpConnectInstructionsComponent);
    fixture.componentRef.setInput('internetMode', options.internetMode ?? false);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };
  const guide = (id: string): HTMLDetailsElement => host.querySelector(`#${id}`) as HTMLDetailsElement;

  beforeEach(() => {
    clipboard = { writeText: vi.fn().mockResolvedValue(undefined) };
    Object.defineProperty(navigator, 'clipboard', { value: clipboard, configurable: true });
  });

  afterEach(() => {
    TestBed.resetTestingModule();
    vi.restoreAllMocks();
  });

  it('says in one sentence that any tool speaking MCP can read the notes, with the address and a key', async () => {
    await open();

    expect(textOf(host.querySelector('#mcp-connect-intro'))).toBe(
      'Any AI tool that speaks MCP can read your notes, but never change them. All it needs is this address and a key.',
    );
  });

  it('names the local address of Distill and copies it with an icon command', async () => {
    await open();

    expect(textOf(host.querySelector('#mcp-connect-address'))).toBe(ADDRESS);
    (host.querySelector('#mcp-connect-address-copy') as HTMLButtonElement).click();
    await settle(fixture);

    expect(clipboard.writeText).toHaveBeenCalledWith(ADDRESS);
    expect(textOf(host.querySelector('#mcp-connect-address-copy-status'))).toBe('The address is copied.');
  });

  it('says how to copy the address by hand when the clipboard refuses', async () => {
    clipboard.writeText.mockRejectedValue(new Error('denied'));
    await open();

    (host.querySelector('#mcp-connect-address-copy') as HTMLButtonElement).click();
    await settle(fixture);

    expect(textOf(host.querySelector('#mcp-connect-address-copy-status'))).toBe(
      'The address could not be copied. Select it and press Ctrl+C.',
    );
  });

  it('says in the local mode that only tools on this computer connect and tools on the internet follow later', async () => {
    await open();

    expect(textOf(host.querySelector('#mcp-connect-local-only'))).toBe(
      'In the local mode only tools on this computer connect. ChatGPT and claude.ai follow later, when Distill runs on a server.',
    );
    expect(host.querySelector('#mcp-connect-internet-later')).toBeNull();
  });

  it('shows only the note that access over the internet follows later in the internet mode: no address, no copy, no guides', async () => {
    await open({ internetMode: true });

    expect(textOf(host.querySelector('#mcp-connect-internet-later'))).toBe(
      'This installation runs in the internet mode. Access for AI tools over the internet follows later.',
    );
    for (const id of ['mcp-connect-intro', 'mcp-connect-any-tool', 'mcp-connect-address', 'mcp-connect-address-copy', 'mcp-connect-local-only', 'mcp-connect-code', 'mcp-connect-desktop']) {
      expect(host.querySelector(`#${id}`)).toBeNull();
    }
    expect(host.querySelectorAll('button, details, pre').length).toBe(0);
  });

  it('explains in a collapsed text with its own title how any tool connects: address and the key as a bearer token', async () => {
    await open();

    expect(textOf(host.querySelector('#mcp-connect-any-tool-toggle'))).toBe('How any tool connects');
    expect(host.querySelector('#mcp-connect-any-tool-toggle')?.getAttribute('aria-expanded')).toBe('false');
    expect(textOf(host.querySelector('#mcp-connect-any-tool'))).toContain('send the key as a bearer token in the header «Authorization»');
  });

  it('keeps both guides closed until the owner opens one', async () => {
    await open();

    expect(guide('mcp-connect-code').tagName).toBe('DETAILS');
    expect(guide('mcp-connect-code').open).toBe(false);
    expect(textOf(guide('mcp-connect-code').querySelector('summary'))).toBe('Instructions for Claude Code');
    expect(guide('mcp-connect-desktop').open).toBe(false);
    expect(textOf(guide('mcp-connect-desktop').querySelector('summary'))).toBe('Instructions for Claude Desktop');
  });

  it('shows the Claude Code line with the address and a placeholder, word for word', async () => {
    await open();

    expect(host.querySelector('#mcp-connect-code-command')?.textContent).toBe(CODE_LINE);
    expect(textOf(guide('mcp-connect-code'))).toContain('environment variable named DISTILL_MCP_KEY, never into a file');
    expect(textOf(guide('mcp-connect-code'))).toContain('Run the line in PowerShell or Bash, not in cmd.exe.');
    expect(textOf(guide('mcp-connect-code'))).toContain('The single quotes keep the key itself out of the line.');
  });

  it('shows the Claude Desktop entry with mcp-remote, the address, the variable and a placeholder, word for word', async () => {
    await open();

    expect(textOf(host.querySelector('#mcp-connect-desktop-bridge'))).toBe(
      'Tools that speak MCP only over stdio need a bridge such as mcp-remote. Claude Desktop is one of them; mcp-remote requires Node.js.',
    );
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

  it.each(['de', 'fr', 'it'])('keeps the address, the quoted header with the variable and the desktop lines in %s', async (language) => {
    await open({ language });

    const code = host.querySelector('#mcp-connect-code-command')?.textContent ?? '';
    const desktop = host.querySelector('#mcp-connect-desktop-config')?.textContent ?? '';
    expect(code).toBe(CODE_LINE);
    expect(desktop).toContain(`"args": ["mcp-remote", "${ADDRESS}", "--header", "Authorization:Bearer \${DISTILL_MCP}"],`);
    expect(desktop).toContain('"env": { "DISTILL_MCP": "<');
  });

  it('has only the copy command for the address and never the key: a variable or a placeholder stands where the key goes', async () => {
    await open();

    const commands = [...host.querySelectorAll('button:not(.explanation-toggle):not(.explanation-speak):not(.explain-ask), a[href]')].map((element) => element.id);
    expect(commands).toEqual(['mcp-connect-address-copy']);
    expect(host.innerHTML).not.toContain('distill_mcp_');
  });
});
