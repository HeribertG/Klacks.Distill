// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The instructions to connect a tool to Distill, shown under the keys: the address of Distill for tools, the line for Claude Code
 * (the key comes from the environment variable DISTILL_MCP_KEY, with the warning never to use the project scope), the entry for Claude Desktop (through the helper mcp-remote, with the warning that the key then stands in plain text in its
 * configuration file and the hint about --allow-http), and the sentence that ChatGPT and claude.ai cannot reach Distill on this
 * computer yet. The lines come from the language files, with the address filled in; where the key goes there is a placeholder or the name of a
 * variable: the real key is never put in here, it stays in the one-time dialog.
 * @param address - The address of the endpoint for tools on this computer
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { MCP_ENDPOINT_URL } from '../../../domain/constants/mcp.constants';
import { ExplanationComponent } from '../../shared/explanation/explanation.component';

@Component({
  selector: 'app-mcp-connect-instructions',
  imports: [TranslateModule, ExplanationComponent],
  templateUrl: './mcp-connect-instructions.component.html',
  styleUrl: './mcp-connect-instructions.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class McpConnectInstructionsComponent {
  protected readonly address = MCP_ENDPOINT_URL;
  protected readonly lineParams = { url: MCP_ENDPOINT_URL };
}
