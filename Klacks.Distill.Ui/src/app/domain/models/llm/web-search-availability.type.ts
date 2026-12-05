// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What became of the web search of the provider discovery, as the API names it: NotAvailable (none was asked for), Done (it ran),
 * SkippedBudget (the daily limit of searches or the token budget of the day is reached), NotConfigured (the default model's
 * provider has no supported search, is switched off or has no key) or Failed (the search did not work).
 */
export type WebSearchAvailability = 'NotAvailable' | 'Done' | 'SkippedBudget' | 'NotConfigured' | 'Failed';
