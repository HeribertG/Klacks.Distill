// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The outcome of downloading the packed vault extension: the zip (for the caller to save) or the i18n key of the refusal, or that the
 * session ended.
 * @param file - The zip; null when it was refused
 * @param errorKey - i18n key of the refusal; null when it worked or the session ended
 * @param sessionEnded - True when the API answered 401
 */
export interface VaultExtensionDownloadResult {
  readonly file: Blob | null;
  readonly errorKey: string | null;
  readonly sessionEnded: boolean;
}
