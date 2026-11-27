// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells why the default model cannot write notes, as an i18n key with the names it needs, or null when it can. Mirrors the
 * rule of the API (LlmProviderReadiness, LlmProviderEndpointRule), checked in this order: no default model, the default
 * model is off, its provider is missing, off, needs a key that is not stored, has no address, or has an address the API
 * does not allow (only https; plain http only to this computer, or to another one when no key is needed and none is
 * stored; never with a user name in the address). An address that cannot be read here gives no warning, because a wrong
 * warning is worse than a missing one.
 * @param providers - The AI providers as the API lists them
 * @param models - The configured models as the API lists them
 */
import { DefaultModelProblem } from '../models/llm/default-model-problem.interface';
import { LlmModel } from '../models/llm/llm-model.interface';
import { LlmProvider } from '../models/llm/llm-provider.interface';

const HTTPS = 'https:';
const HTTP = 'http:';
const LOCAL_HOST_NAME = 'localhost';
const IPV6_LOOPBACK = '[::1]';
const IPV4_LOOPBACK = /^127(?:\.\d{1,3}){3}$/;
const REASON_KEYS = {
  noDefault: 'ai-settings.readiness.no-default',
  modelOff: 'ai-settings.readiness.model-off',
  providerMissing: 'ai-settings.readiness.provider-missing',
  providerOff: 'ai-settings.readiness.provider-off',
  keyMissing: 'ai-settings.readiness.key-missing',
  addressMissing: 'ai-settings.readiness.address-missing',
  addressNotAllowed: 'ai-settings.readiness.address-not-allowed',
} as const;

const problem = (reasonKey: string, params: Readonly<Record<string, string>> = {}): DefaultModelProblem => ({ reasonKey, params });

const isThisComputer = (hostname: string): boolean => {
  const host = hostname.toLowerCase();
  return host === LOCAL_HOST_NAME || host === IPV6_LOOPBACK || IPV4_LOOPBACK.test(host);
};

const addressAllowed = (provider: LlmProvider, address: URL): boolean => {
  if (address.username !== '' || address.password !== '') return false;
  if (address.protocol === HTTPS) return true;
  return address.protocol === HTTP && (isThisComputer(address.hostname) || (!provider.requiresApiKey && !provider.hasApiKey));
};

const parsed = (address: string): URL | null => {
  try {
    return new URL(address);
  } catch {
    return null;
  }
};

export function defaultModelProblem(providers: readonly LlmProvider[], models: readonly LlmModel[]): DefaultModelProblem | null {
  const model = models.find((candidate) => candidate.isDefault);
  if (model === undefined) return problem(REASON_KEYS.noDefault);
  if (!model.isEnabled) return problem(REASON_KEYS.modelOff, { model: model.modelName });
  const provider = providers.find((candidate) => candidate.providerId === model.providerId);
  if (provider === undefined) return problem(REASON_KEYS.providerMissing, { model: model.modelName });
  const names = { model: model.modelName, provider: provider.providerName };
  if (!provider.isEnabled) return problem(REASON_KEYS.providerOff, names);
  if (provider.requiresApiKey && !provider.hasApiKey) return problem(REASON_KEYS.keyMissing, names);
  const address = (provider.baseUrl ?? '').trim();
  if (address === '') return problem(REASON_KEYS.addressMissing, names);
  const url = parsed(address);
  if (url !== null && !addressAllowed(provider, url)) return problem(REASON_KEYS.addressNotAllowed, names);
  return null;
}
