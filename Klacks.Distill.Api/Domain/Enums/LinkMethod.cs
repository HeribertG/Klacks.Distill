// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How a link is shown on the phone: a QR code to scan, or a pairing code to type in (WhatsApp only, design D9).
/// </summary>
public enum LinkMethod
{
    Qr = 0,
    Code = 1,
}
