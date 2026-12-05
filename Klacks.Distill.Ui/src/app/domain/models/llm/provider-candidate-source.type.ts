// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Where a candidate of the discovery comes from: catalog (Distill's fixed list of known providers) or web (proposed by the
 * optional web search; unverified, the owner must check the host before entering a key).
 */
export type ProviderCandidateSource = 'catalog' | 'web';
