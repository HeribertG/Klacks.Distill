// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Turns the text of the field of the mishearings into the list the API stores and back: the text is split at each comma, every
 * part is trimmed and empty parts are dropped; the list is shown joined with a comma and a space.
 * @param text - The comma-separated text of the field
 * @param mishearings - The stored list of mishearings
 */
import { SPEECH_GLOSSARY_LIST_SEPARATOR, SPEECH_GLOSSARY_MISHEARING_SEPARATOR } from '../constants/speech-glossary.constants';

export function splitMishearings(text: string): string[] {
  return text
    .split(SPEECH_GLOSSARY_MISHEARING_SEPARATOR)
    .map((part) => part.trim())
    .filter((part) => part !== '');
}

export function joinMishearings(mishearings: readonly string[]): string {
  return mishearings.join(SPEECH_GLOSSARY_LIST_SEPARATOR);
}
