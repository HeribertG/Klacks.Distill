// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The fixed words of the access for external AI tools (MCP): the masking and the state of a key and the refusal names as the API
 * writes them, the longest label, the address a tool connects to, and the numbers the texts name (they equal the limits of the API).
 */
export const McpMaskingValue = {
  MASKED: 'Masked',
  UNMASKED: 'Unmasked',
} as const;

export const McpKeyStateValue = {
  ACTIVE: 'Active',
  EXPIRED: 'Expired',
  REVOKED: 'Revoked',
} as const;

export const McpRefusalResult = {
  TOO_MANY_KEYS: 'TooManyTokens',
  LABEL_INVALID: 'LabelInvalid',
  DISABLED_BY_CONFIGURATION: 'DisabledByConfiguration',
  NOT_AVAILABLE_IN_INTERNET_MODE: 'NotAvailableInInternetMode',
} as const;

export const MCP_KEY_LABEL_MAX_LENGTH = 60;
export const MCP_KEY_LIFETIME_DAYS = 90;
export const MCP_MAX_ACTIVE_KEYS = 10;
/**
 * The address a tool connects to. It mirrors the setting Urls of the API (the default http://127.0.0.1:5080); the Ui cannot read
 * that setting, so an installation that listens on another port shows a wrong address here. Known limit.
 */
export const MCP_ENDPOINT_URL = 'http://127.0.0.1:5080/mcp';
