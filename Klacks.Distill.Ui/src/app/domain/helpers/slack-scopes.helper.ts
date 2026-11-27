// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Picks the scope names of a refused Slack key (412) that the UI knows from the Slack app manifest, in the order of the
 * manifest and each once. Anything else in the answer (an unknown name, a number, an object, markup) is left out, so no
 * text from the answer reaches the page unless it is a known scope name.
 * @param value - The missingScopes value of the answer body, of unknown shape
 */
import { SLACK_USER_SCOPES } from '../constants/slack-user-scopes.constants';

export function knownSlackScopes(value: unknown): readonly string[] {
  if (!Array.isArray(value)) return [];
  return SLACK_USER_SCOPES.filter((scope) => value.includes(scope));
}
