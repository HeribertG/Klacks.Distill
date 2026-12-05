// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// Makes and reads the recovery codes (login design §7.1): <see cref="RecoveryCodeDefaults.Count"/> new codes drawn uniformly from
/// <see cref="RecoveryCodeDefaults.Alphabet"/> by the system's cryptographic random source, shown in two groups. <see cref="Normalize"/>
/// is the one rule for a typed code: letter case, spaces and the group separator do not matter, anything else makes it no code. Only the
/// normalized form is ever hashed or compared.
/// </summary>
public static class RecoveryCodes
{
    /// <summary>New codes in their display form (<c>XXXXX-XXXXX</c>), all different.</summary>
    public static IReadOnlyList<string> Generate()
    {
        var codes = new HashSet<string>(StringComparer.Ordinal);
        while (codes.Count < RecoveryCodeDefaults.Count)
        {
            codes.Add(new string(RandomNumberGenerator.GetItems<char>(RecoveryCodeDefaults.Alphabet, RecoveryCodeDefaults.Length)));
        }

        return [.. codes.Select(Display)];
    }

    /// <param name="typed">The code as typed</param>
    /// <returns>The code in upper case without spaces and separators, or null when it is not a code of the alphabet and length</returns>
    public static string? Normalize(string? typed)
    {
        if (typed is null || typed.Length > RecoveryCodeDefaults.InputLength)
        {
            return null;
        }

        var code = string.Concat(typed
            .Where(character => !char.IsWhiteSpace(character) && character != RecoveryCodeDefaults.GroupSeparator)
            .Select(char.ToUpperInvariant));
        return code.Length == RecoveryCodeDefaults.Length && code.All(character => RecoveryCodeDefaults.Alphabet.Contains(character))
            ? code
            : null;
    }

    private static string Display(string code) =>
        $"{code[..RecoveryCodeDefaults.GroupLength]}{RecoveryCodeDefaults.GroupSeparator}{code[RecoveryCodeDefaults.GroupLength..]}";
}
