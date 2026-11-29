// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

public sealed record LlmModelSyncResult(DateTime SyncedAt, List<ProviderSyncSummary> Providers);
