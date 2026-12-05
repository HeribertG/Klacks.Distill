// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import {
  faArrowUpRightFromSquare,
  faCircleCheck,
  faCircleMinus,
  faCircleQuestion,
  faCircleXmark,
  faGlobe,
  faKey,
  faTriangleExclamation,
  IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import { CandidateImportStatus } from '../../../../../application/ai-settings/candidate-import-status.type';
import { ProviderCandidateSource } from '../../../../../domain/models/llm/provider-candidate-source.type';
import { ProviderConnectivity } from '../../../../../domain/models/llm/provider-connectivity.type';
import { WebSearchAvailability } from '../../../../../domain/models/llm/web-search-availability.type';

export const DOCS_ICON = faArrowUpRightFromSquare;
export const WEB_SEARCH_ICON = faGlobe;
export const WEB_RISK_ICON = faTriangleExclamation;

export const WEB_SOURCE: ProviderCandidateSource = 'web';

export const WEB_SEARCH_PROVIDER_NAMES: readonly string[] = ['DeepSeek', 'Anthropic'];
export const WEB_SEARCH_PROVIDER_SEPARATOR = ', ';

export const WEB_SEARCH_DONE: WebSearchAvailability = 'Done';
export const WEB_SEARCH_NOTHING_NEW_KEY = 'ai-settings.provider.discover-search-nothing-new';

export const WEB_SEARCH_TEXT_KEYS: Readonly<Record<WebSearchAvailability, string>> = {
  NotAvailable: 'ai-settings.provider.discover-search-failed',
  Done: 'ai-settings.provider.discover-search-done',
  SkippedBudget: 'ai-settings.provider.discover-search-skipped-budget',
  NotConfigured: 'ai-settings.provider.discover-search-not-configured',
  Failed: 'ai-settings.provider.discover-search-failed',
};

export const IMPORT_STATUS_ICONS: Readonly<Record<CandidateImportStatus, IconDefinition>> = {
  created: faCircleCheck,
  exists: faCircleQuestion,
  failed: faCircleXmark,
  skipped: faCircleMinus,
};

export const IMPORT_STATUS_TEXT_KEYS: Readonly<Record<CandidateImportStatus, string | null>> = {
  created: 'ai-settings.provider.discover-result-created',
  exists: 'ai-settings.provider.discover-result-exists',
  failed: null,
  skipped: 'ai-settings.provider.discover-result-skipped',
};

export const CONNECTIVITY_ICONS: Readonly<Record<ProviderConnectivity, IconDefinition>> = {
  Reachable: faCircleCheck,
  ReachableNeedsKey: faKey,
  Unknown: faCircleQuestion,
  Unreachable: faCircleXmark,
};

export const CONNECTIVITY_TEXT_KEYS: Readonly<Record<ProviderConnectivity, string>> = {
  Reachable: 'ai-settings.provider.discover-reachable',
  ReachableNeedsKey: 'ai-settings.provider.discover-reachable-needs-key',
  Unknown: 'ai-settings.provider.discover-unknown',
  Unreachable: 'ai-settings.provider.discover-unreachable',
};

export const UNREACHABLE: ProviderConnectivity = 'Unreachable';
