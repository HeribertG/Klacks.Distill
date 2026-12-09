// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Runs inside the login page (isolated world, top frame only) and fills one login form once: it re-checks that it is the top frame
 * and that the page origin is exactly the expected one (otherwise it answers "wrong-address"), waits up to the given time for a visible, enabled password field (or, in the
 * first step of a two-step login, a username field alone), sets the values through the native value setter and fires input and change
 * events so frameworks notice. The fill can be limited to one path, the path of the stored login address, so a form on another page
 * of the same site is never taken for the login; the path is checked again on every look. A dry run looks for the form in the same way, reports what a fill
 * would do and changes nothing; it carries no secret. A form whose own address, or the address of one of its submit controls, leads to
 * another origin is refused, in the dry run too; the addresses are read as attributes, so a field named "action" cannot hide them. The
 * function never submits, never clicks and reads nothing back. It stays
 * self-contained because the browser serialises it into the page.
 * @param request - Expected origin, username, password, mode (full or password-only), the only path to fill on (null for any path),
 * whether this is a dry run, wait time and poll interval
 */
import type { FillOutcome } from './fill-outcome.type.js';
import type { FillRequest } from './fill-request.interface.js';

export async function fillInPage(request: FillRequest): Promise<FillOutcome> {
  const passwordSelector = 'input[type="password"]';
  const usernameSelector = 'input[autocomplete="username"], input[type="email"], input[type="text"], input[type="tel"], input:not([type])';
  const usernameAutocomplete = 'username';
  const emailType = 'email';
  const hiddenType = 'hidden';
  const noDisplay = 'none';
  const actionAttribute = 'action';
  const submitTargetAttribute = 'formaction';
  const submitTargetSelector = '[formaction]';
  const sameDocument = '';
  const hiddenVisibility = 'hidden';

  if (window.top !== window || window.location.origin !== request.expectedOrigin) return 'wrong-address';

  const isUsable = (input: HTMLInputElement): boolean => {
    if (input.disabled || input.readOnly || input.type === hiddenType) return false;
    for (let node: HTMLElement | null = input; node !== null; node = node.parentElement) {
      const style = window.getComputedStyle(node);
      if (node.hidden || style.display === noDisplay || style.visibility === hiddenVisibility) return false;
    }
    return input.getClientRects().length > 0;
  };

  const setValue = (input: HTMLInputElement, value: string): void => {
    const setter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')?.set;
    if (setter === undefined || request.dryRun) return;
    input.focus();
    setter.call(input, value);
    input.dispatchEvent(new Event('input', { bubbles: true }));
    input.dispatchEvent(new Event('change', { bubbles: true }));
  };

  const leadsElsewhere = (target: string | null): boolean => {
    if (target === null || target === sameDocument) return false;
    try {
      return new URL(target, document.baseURI).origin !== request.expectedOrigin;
    } catch {
      return true;
    }
  };

  const submitsElsewhere = (form: HTMLFormElement): boolean => {
    const controls = Array.from(Document.prototype.querySelectorAll.call(document, submitTargetSelector)).filter(
      (control) => (control as HTMLButtonElement).form === form,
    );
    return (
      leadsElsewhere(Element.prototype.getAttribute.call(form, actionAttribute)) ||
      controls.some((control) => leadsElsewhere(control.getAttribute(submitTargetAttribute)))
    );
  };

  const findUsername = (scope: ParentNode, before: HTMLInputElement | null): HTMLInputElement | null => {
    const candidates = Array.from(scope.querySelectorAll<HTMLInputElement>(usernameSelector)).filter(isUsable);
    const preferred =
      candidates.find((input) => input.autocomplete === usernameAutocomplete) ?? candidates.find((input) => input.type === emailType);
    if (preferred !== undefined) return preferred;
    const preceding =
      before === null
        ? candidates
        : candidates.filter((input) => (input.compareDocumentPosition(before) & Node.DOCUMENT_POSITION_FOLLOWING) !== 0);
    return preceding.at(-1) ?? null;
  };

  const attempt = (): FillOutcome | null => {
    if (request.onlyOnPath !== null && window.location.pathname !== request.onlyOnPath) return null;
    const password = Array.from(document.querySelectorAll<HTMLInputElement>(passwordSelector)).find(isUsable) ?? null;
    if (password !== null) {
      if (password.form !== null && submitsElsewhere(password.form)) return 'refused';
      if (request.mode === 'full' && password.form !== null) {
        const username = findUsername(password.form, password);
        if (username !== null) setValue(username, request.username);
      }
      setValue(password, request.password);
      return 'filled';
    }
    if (request.mode === 'full') {
      for (const form of Array.from(document.forms)) {
        const username = findUsername(form, null);
        if (username !== null) {
          if (submitsElsewhere(form)) return 'refused';
          setValue(username, request.username);
          return 'username-only';
        }
      }
    }
    return null;
  };

  const deadline = Date.now() + request.waitMs;
  for (;;) {
    const outcome = attempt();
    if (outcome !== null) return outcome;
    if (Date.now() >= deadline) return 'no-form';
    await new Promise((resolve) => setTimeout(resolve, request.pollMs));
  }
}
