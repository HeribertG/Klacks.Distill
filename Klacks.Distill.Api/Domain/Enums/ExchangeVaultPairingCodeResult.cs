// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How the exchange of a pairing code for a device token ended. The member names are the words the extension reads from the refusal
/// body (<c>CodeInvalid</c>, <c>TooManyDevices</c>), so they are never renamed.
/// </summary>
public enum ExchangeVaultPairingCodeResult
{
    Paired,
    CodeInvalid,
    OriginInvalid,
    NameInvalid,
    TooManyDevices,
}
