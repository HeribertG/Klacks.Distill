// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faArrowUpRightFromSquare, faCircleCheck, faCircleMinus, faCircleQuestion, faCircleXmark, faKey, IconDefinition } from '@fortawesome/free-solid-svg-icons';
import { CandidateImportStatus } from '../../../../../application/ai-settings/candidate-import-status.type';
import { ProviderConnectivity } from '../../../../../domain/models/llm/provider-connectivity.type';

export const DOCS_ICON = faArrowUpRightFromSquare;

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
