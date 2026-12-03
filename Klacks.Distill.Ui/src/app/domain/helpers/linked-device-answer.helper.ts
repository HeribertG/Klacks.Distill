// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the answers of the linking routes without trusting their shape: the refusal kind of a refused start (the kind text of its body,
 * null when there is none; which kinds have a text decides the application), whether a start answer is usable (a link id and an end time), and the step of a link
 * state (the QR string or the pairing code with its display kind) only when the phase is Step and both are filled text. The link
 * data is a secret while it is valid: these functions only hand it on and keep nothing.
 * @param body - The body of an answer, as it came from the API
 * @param status - A link state from GET /api/linked-device-links/{linkId}
 */
import { LinkMethod } from '../models/linked-devices/link-method.type';
import { LinkStatus } from '../models/linked-devices/link-status.interface';
import { LinkStep } from '../models/linked-devices/link-step.interface';
import { StartedLink } from '../models/linked-devices/started-link.interface';

const LINK_METHODS: readonly LinkMethod[] = ['Qr', 'Code'];
const STEP_PHASE = 'Step';

const isRecord = (value: unknown): value is Readonly<Record<string, unknown>> =>
  typeof value === 'object' && value !== null && !Array.isArray(value);

const isFilledText = (value: unknown): value is string => typeof value === 'string' && value !== '';

export function linkRefusalKindOf(body: unknown): string | null {
  if (!isRecord(body)) return null;
  const kind = body['kind'];
  return isFilledText(kind) ? kind : null;
}

export function isStartedLink(body: unknown): body is StartedLink {
  return isRecord(body) && isFilledText(body['linkId']) && isFilledText(body['expiresUtc']);
}

export function linkStepOf(status: LinkStatus): LinkStep | null {
  if (status.phase !== STEP_PHASE || !isFilledText(status.data)) return null;
  const display = LINK_METHODS.find((method) => method === status.display);
  return display === undefined ? null : { display, data: status.data };
}
