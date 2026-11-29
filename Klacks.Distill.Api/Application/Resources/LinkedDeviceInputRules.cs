// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The shape of a phone number for a pairing code: <c>+</c> and 8 to 15 digits (E.164), nothing else, not even a line break at the
/// end. Model validation checks it on the request; <see cref="IsPhone"/> checks it again where the number is used.
/// </summary>
public static partial class LinkedDeviceInputRules
{
    public const string PhonePattern = @"\A\+[0-9]{8,15}\z";

    public static bool IsPhone(string? phone) => phone is not null && Phone().IsMatch(phone);

    [GeneratedRegex(PhonePattern, RegexOptions.CultureInvariant)]
    private static partial Regex Phone();
}
