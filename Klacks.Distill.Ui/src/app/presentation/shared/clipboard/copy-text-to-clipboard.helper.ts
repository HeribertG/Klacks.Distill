// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Puts a text on the system clipboard and says whether the clipboard took it: false for an empty text, a browser without
 * clipboard access, a refusal of the clipboard and a clipboard that throws at once; it never throws or rejects itself.
 * @param text - The text to copy
 */
export async function copyTextToClipboard(text: string | null | undefined): Promise<boolean> {
  try {
    const clipboard = globalThis.navigator?.clipboard;
    if (!text || !clipboard) return false;
    await clipboard.writeText(text);
    return true;
  } catch {
    return false;
  }
}
