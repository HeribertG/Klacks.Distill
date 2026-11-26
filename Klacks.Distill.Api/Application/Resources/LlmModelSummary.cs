// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

public sealed record LlmModelSummary(
    string ModelId,
    string ModelName,
    string ApiModelId,
    string ProviderId,
    bool IsEnabled,
    bool IsDefault);
