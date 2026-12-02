// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The reason an assistant turn did not give an answer: one of the codes of the API (the enum AssistantErrorCode), or Unreachable (no
 * answer from Distill at all, or the connection broke) and SessionEnded (HTTP 401), which the client decides.
 */
import { ASSISTANT_CLIENT_ERROR_CODES, ASSISTANT_SERVER_ERROR_CODES } from '../../constants/assistant-error-codes.constants';

export type AssistantServerErrorCode = (typeof ASSISTANT_SERVER_ERROR_CODES)[number];

export type AssistantErrorCode = AssistantServerErrorCode | (typeof ASSISTANT_CLIENT_ERROR_CODES)[number];
