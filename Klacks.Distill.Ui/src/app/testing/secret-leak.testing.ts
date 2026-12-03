// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Finds where a secret (a QR string, a pairing code, a phone number) shows up: in a part of the page (every attribute of every
 * element, every text node and the value of every input and text area, as "tag@attribute", "tag#text" or "tag.value"), and outside
 * the page (the title, the address, local and session storage, the cookies and the history state). Specs use it to prove that a
 * secret appears only where the page has to show it.
 * @param root - The part of the page to search
 * @param secret - The text that must not appear
 */
export const secretPlacesIn = (root: Element, secret: string): string[] => {
  const places: string[] = [];
  const elements = [root, ...Array.from(root.querySelectorAll('*'))];
  for (const element of elements) {
    for (const attribute of Array.from(element.attributes)) {
      if (attribute.value.includes(secret)) places.push(`${element.tagName.toLowerCase()}@${attribute.name}`);
    }
    for (const node of Array.from(element.childNodes)) {
      if (node.nodeType === Node.TEXT_NODE && (node.textContent ?? '').includes(secret)) places.push(`${element.tagName.toLowerCase()}#text`);
    }
    const isField = element instanceof HTMLInputElement || element instanceof HTMLTextAreaElement;
    if (isField && element.value.includes(secret)) places.push(`${element.tagName.toLowerCase()}.value`);
  }
  return places;
};

const storageText = (storage: Storage): string =>
  JSON.stringify(Array.from({ length: storage.length }, (_, index) => storage.key(index)).map((key) => [key, key === null ? null : storage.getItem(key)]));

export const secretPlacesOutsideThePage = (secret: string): string[] => {
  const places: [string, string][] = [
    ['title', document.title],
    ['location', window.location.href],
    ['localStorage', storageText(localStorage)],
    ['sessionStorage', storageText(sessionStorage)],
    ['cookie', document.cookie],
    ['history.state', JSON.stringify(history.state) ?? ''],
  ];
  return places.filter(([, text]) => text.includes(secret)).map(([name]) => name);
};
