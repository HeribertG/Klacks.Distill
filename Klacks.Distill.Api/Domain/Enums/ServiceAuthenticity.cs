// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The verdict on a mail that claims a known service, decided once at capture from the own mail provider's verdict:
/// <see cref="None"/> (no claim, or no usable verdict: an ordinary mail), <see cref="Verified"/> (the provider proved the service's
/// domain), <see cref="Failed"/> (the provider's check failed under the narrowed rule: a forgery). Stored as a number: append only.
/// </summary>
public enum ServiceAuthenticity
{
    None = 0,
    Verified = 1,
    Failed = 2,
}
