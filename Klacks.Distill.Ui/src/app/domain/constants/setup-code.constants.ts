// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one-time setup code of the internet mode, as the API makes it (SetupCodeRules): SETUP_CODE_LENGTH characters from
 * SETUP_CODE_ALPHABET in groups joined by SETUP_CODE_SEPARATOR, at most SETUP_CODE_MAX_LENGTH characters typed. The Api test
 * SetupCodeMirrorTests keeps these values equal to SetupCodeRules. The setup link carries it in the URL fragment under
 * SETUP_CODE_FRAGMENT_KEY (/setup#code=XXXX-XXXX-XXXX-XXXX), which a browser never sends to the server.
 */
export const SETUP_CODE_ALPHABET = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';
export const SETUP_CODE_LENGTH = 16;
export const SETUP_CODE_SEPARATOR = '-';
export const SETUP_CODE_MAX_LENGTH = 64;
export const SETUP_CODE_FRAGMENT_KEY = 'code';
