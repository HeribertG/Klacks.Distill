// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The short instructions to connect a tool to Distill, shown under the keys: one sentence that any tool speaking MCP can read the
 * notes with the address and a key, the address with a command to copy it, one sentence on who can connect (in the local mode only
 * tools on this computer, tools on the internet follow later; in the internet mode the note that this access follows later), and
 * two guides that start closed: Claude Code (the key from the environment variable DISTILL_MCP_KEY, with the warning never to use
 * the project scope) and Claude Desktop (through the helper mcp-remote, with the warning that the key stands in plain text in its
 * configuration file and the hint about --allow-http). Where the key goes there is a placeholder or the name of a variable: the
 * real key is never put in here, it stays in the one-time dialog.
 * @param internetMode - True when the installation runs in the internet mode
 * @param copyState - Whether the last copy of the address worked
 */
import { ChangeDetectionStrategy, Component, input, signal } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { MCP_ENDPOINT_URL } from '../../../domain/constants/mcp.constants';
import { copyTextToClipboard } from '../../shared/clipboard/copy-text-to-clipboard.helper';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { CopyState } from '../mailboxes/device-code-dialog/copy-state.type';
import { MCP_ICONS } from './mcp-icons.constants';

@Component({
  selector: 'app-mcp-connect-instructions',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective],
  templateUrl: './mcp-connect-instructions.component.html',
  styleUrl: './mcp-connect-instructions.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class McpConnectInstructionsComponent {
  readonly internetMode = input(false);

  protected readonly icons = MCP_ICONS;
  protected readonly address = MCP_ENDPOINT_URL;
  protected readonly lineParams = { url: MCP_ENDPOINT_URL };
  protected readonly copyState = signal<CopyState>('idle');

  protected copyAddress(): void {
    this.copyState.set('idle');
    void copyTextToClipboard(this.address).then((copied) => this.copyState.set(copied ? 'copied' : 'failed'));
  }
}
