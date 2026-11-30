// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum WebCandidateRejection
{
    BadShape = 0,
    BadName = 1,
    BadUrl = 2,
    BadId = 3,
    TooMany = 4,
}
