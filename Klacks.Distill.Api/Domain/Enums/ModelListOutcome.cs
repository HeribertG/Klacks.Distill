// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum ModelListOutcome
{
    Listed = 0,
    NoKey = 1,
    Unreachable = 2,
    ProviderError = 3,
    KeyRejected = 4,
    DestinationNotApproved = 5,
}
