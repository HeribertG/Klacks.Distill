// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Input limits of the second factor, the same as the API's: an authenticator code is 6 digits (spaces are allowed while typing, at
 * most TOTP_INPUT_MAX_LENGTH characters), a recovery code at most RECOVERY_CODE_INPUT_MAX_LENGTH characters. RECOVERY_CODES_FILE_NAME
 * names the text file of the download.
 */
export const TOTP_CODE_DIGITS = 6;
export const TOTP_INPUT_MAX_LENGTH = 16;
export const RECOVERY_CODE_INPUT_MAX_LENGTH = 32;
export const RECOVERY_CODES_FILE_NAME = 'distill-recovery-codes.txt';
