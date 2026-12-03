// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One step of a running link: the QR string or the pairing code, shown while the step lasts and never stored.
 * @param display - Whether data is a QR string or a pairing code
 * @param data - The QR string or the pairing code
 */
import { LinkMethod } from './link-method.type';

export interface LinkStep {
  readonly display: LinkMethod;
  readonly data: string;
}
