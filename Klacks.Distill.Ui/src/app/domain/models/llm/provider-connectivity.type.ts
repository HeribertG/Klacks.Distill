// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * How a known provider answered the probe of the discovery: Reachable (2xx), ReachableNeedsKey (401 or 403), Unknown (the host
 * answered, but not as an API that lists models) or Unreachable (no answer).
 */
export type ProviderConnectivity = 'Unknown' | 'Reachable' | 'ReachableNeedsKey' | 'Unreachable';
