// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum ProcessingState
{
    Pending = 0,
    Distilled = 1,
    Bulk = 2,
    Failed = 3,
}