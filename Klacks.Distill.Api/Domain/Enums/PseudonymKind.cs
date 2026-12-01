// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What a pseudonym token stands for: a name (or name part, handle or host), a mail address, a phone number, a web address, an IBAN,
/// a Swiss AHV number or a long reference number.
/// </summary>
public enum PseudonymKind
{
    Name,
    Mail,
    Phone,
    Url,
    Iban,
    Ahv,
    Reference,
}
