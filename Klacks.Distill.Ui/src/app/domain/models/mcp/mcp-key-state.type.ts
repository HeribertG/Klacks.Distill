// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { McpKeyStateValue } from '../../constants/mcp.constants';

export type McpKeyState = (typeof McpKeyStateValue)[keyof typeof McpKeyStateValue];
