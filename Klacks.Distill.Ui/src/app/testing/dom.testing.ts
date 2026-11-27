// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Short DOM helpers shared by the component specs: the visible text of an element, typing into a field, letting a
 * fixture settle, and a secret-looking value that must never show up in the page.
 */

export const SECRET_KEY = 'sk-secret-value-12345';

export const textOf = (element: Element | null): string => (element?.textContent ?? '').replace(/\s+/g, ' ').trim();

export const typeInto = (input: HTMLInputElement | HTMLSelectElement, value: string): void => {
  input.value = value;
  input.dispatchEvent(new Event('input', { bubbles: true }));
  input.dispatchEvent(new Event('change', { bubbles: true }));
};

export const settle = async (fixture: { detectChanges: () => void; whenStable: () => Promise<unknown> }): Promise<void> => {
  fixture.detectChanges();
  await fixture.whenStable();
  fixture.detectChanges();
  await fixture.whenStable();
};
