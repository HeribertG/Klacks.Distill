// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum PrivateDestinationClass
{
    Approvable = 0,
    ApprovableWithPort = 1,
    NotPrivate = 2,
    NeverApprovable = 3,
}
