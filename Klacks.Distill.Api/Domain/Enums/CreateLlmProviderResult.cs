// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum CreateLlmProviderResult
{
    Created = 0,
    DuplicateProviderId = 1,
    InvalidBaseUrl = 2,
    InvalidProviderName = 3,
}
