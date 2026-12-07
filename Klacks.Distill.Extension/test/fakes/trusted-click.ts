// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

const IMPLEMENTATION_SYMBOL = 'impl';

function implementationOf(wrapper: object): Record<string, unknown> {
  const symbol = Object.getOwnPropertySymbols(wrapper).find((candidate) => candidate.description === IMPLEMENTATION_SYMBOL);
  if (symbol === undefined) throw new Error('jsdom implementation object not found');
  return (wrapper as Record<symbol, Record<string, unknown>>)[symbol] as Record<string, unknown>;
}

export function trustedClick(target: Element, init: MouseEventInit = {}): MouseEvent {
  const event = new MouseEvent('click', { bubbles: true, cancelable: true, ...init });
  const eventImplementation = implementationOf(event);
  eventImplementation['isTrusted'] = true;
  const targetImplementation = implementationOf(target);
  (targetImplementation['_dispatch'] as (event: unknown) => unknown).call(targetImplementation, eventImplementation);
  return event;
}
