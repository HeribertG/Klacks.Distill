// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { McpMaskingValue } from '../../constants/mcp.constants';

export type McpMasking = (typeof McpMaskingValue)[keyof typeof McpMaskingValue];
