// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The two checksums that separate a real IBAN or card number from digits that only look like one: ISO 7064 mod 97-10 for an IBAN and
/// the Luhn sum for a card number.
/// @param compact - The value without separators; letters count for the IBAN, digits only for the card
/// </summary>

using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

public static class PseudonymChecksums
{
    public static bool IsValidIban(string compact)
    {
        if (compact.Length < PseudonymDefaults.MinimumIbanLength || compact.Length > PseudonymDefaults.MaximumIbanLength)
        {
            return false;
        }

        var remainder = 0;
        for (var i = 0; i < compact.Length; i++)
        {
            var c = char.ToUpperInvariant(compact[(i + PseudonymDefaults.IbanCheckRotation) % compact.Length]);
            if (c is >= '0' and <= '9')
            {
                remainder = (remainder * PseudonymDefaults.DecimalBase + (c - '0')) % PseudonymDefaults.IbanModulus;
            }
            else if (c is >= 'A' and <= 'Z')
            {
                remainder = (remainder * PseudonymDefaults.TwoDigitBase
                    + (c - 'A' + PseudonymDefaults.IbanLetterOffset)) % PseudonymDefaults.IbanModulus;
            }
            else
            {
                return false;
            }
        }

        return remainder == PseudonymDefaults.IbanRemainder;
    }

    public static bool IsValidLuhn(string digits)
    {
        var sum = 0;
        var doubleIt = false;
        for (var i = digits.Length - 1; i >= 0; i--)
        {
            var digit = digits[i] - '0';
            if (digit is < 0 or > PseudonymDefaults.LuhnDoubleBase)
            {
                return false;
            }

            if (doubleIt)
            {
                digit *= PseudonymDefaults.LuhnDoubleFactor;
                if (digit > PseudonymDefaults.LuhnDoubleBase)
                {
                    digit -= PseudonymDefaults.LuhnDoubleBase;
                }
            }

            sum += digit;
            doubleIt = !doubleIt;
        }

        return sum % PseudonymDefaults.LuhnModulus == 0;
    }
}
