// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum DeleteLlmProviderResult
{
    Deleted = 0,
    UnknownProvider = 1,
    HoldsDefaultModel = 2,
}
