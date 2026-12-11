// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum PrivateDestinationLookupOutcome
{
    Listed = 0,
    DestinationNotValid = 1,
    NotAvailableInLocalMode = 2,
}
