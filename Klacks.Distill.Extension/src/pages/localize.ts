// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Puts the translated texts into a page of the extension: an element with data-i18n gets the text as text content, an icon control
 * with data-i18n-attr gets it as tooltip and accessible name. Texts are never inserted as markup.
 * @param root - The page or a part of it
 * @param chromeApi - The extension API (injected for tests)
 */
const TEXT_SELECTOR = '[data-i18n]';
const TOOLTIP_SELECTOR = '[data-i18n-attr]';
const TEXT_ATTRIBUTE = 'data-i18n';
const TOOLTIP_ATTRIBUTE = 'data-i18n-attr';
const ACCESSIBLE_NAME = 'aria-label';

export function setTooltip(element: HTMLElement, text: string): void {
  element.title = text;
  element.setAttribute(ACCESSIBLE_NAME, text);
}

export function localize(root: ParentNode, chromeApi: typeof chrome): void {
  for (const element of Array.from(root.querySelectorAll<HTMLElement>(TEXT_SELECTOR))) {
    element.textContent = chromeApi.i18n.getMessage(element.getAttribute(TEXT_ATTRIBUTE) ?? '');
  }
  for (const element of Array.from(root.querySelectorAll<HTMLElement>(TOOLTIP_SELECTOR))) {
    setTooltip(element, chromeApi.i18n.getMessage(element.getAttribute(TOOLTIP_ATTRIBUTE) ?? ''));
  }
}
