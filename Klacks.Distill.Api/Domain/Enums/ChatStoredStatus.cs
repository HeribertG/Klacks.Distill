// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum ChatStoredStatus
{
    Found = 0,
    Gone = 1,
    Unavailable = 2,
    SignInRequired = 3,
    Failed = 4,
}
