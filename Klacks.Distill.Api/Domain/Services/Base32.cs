// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// Base32 of RFC 4648 (alphabet A-Z, 2-7) without padding, the form authenticator apps take a secret in. Decoding ignores letter case,
/// spaces and padding, and refuses any other character.
/// </summary>
public static class Base32
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int BitsPerSymbol = 5;
    private const int BitsPerByte = 8;
    private const int SymbolMask = 0x1F;
    private const int ByteMask = 0xFF;
    private const char Padding = '=';

    /// <param name="data">The bytes to encode</param>
    public static string Encode(ReadOnlySpan<byte> data)
    {
        var builder = new StringBuilder((data.Length * BitsPerByte + BitsPerSymbol - 1) / BitsPerSymbol);
        var buffer = 0;
        var bits = 0;
        foreach (var value in data)
        {
            buffer = (buffer << BitsPerByte) | value;
            bits += BitsPerByte;
            while (bits >= BitsPerSymbol)
            {
                bits -= BitsPerSymbol;
                builder.Append(Alphabet[(buffer >> bits) & SymbolMask]);
            }
        }

        if (bits > 0)
        {
            builder.Append(Alphabet[(buffer << (BitsPerSymbol - bits)) & SymbolMask]);
        }

        return builder.ToString();
    }

    /// <param name="text">The Base32 text</param>
    /// <param name="data">The decoded bytes, empty when the text is not Base32</param>
    /// <returns>False when the text holds a character outside the alphabet</returns>
    public static bool TryDecode(string text, out byte[] data)
    {
        var output = new List<byte>(text.Length * BitsPerSymbol / BitsPerByte);
        var buffer = 0;
        var bits = 0;
        foreach (var raw in text)
        {
            if (raw == Padding || char.IsWhiteSpace(raw))
            {
                continue;
            }

            var index = Alphabet.IndexOf(char.ToUpperInvariant(raw), StringComparison.Ordinal);
            if (index < 0)
            {
                data = [];
                return false;
            }

            buffer = (buffer << BitsPerSymbol) | index;
            bits += BitsPerSymbol;
            if (bits >= BitsPerByte)
            {
                bits -= BitsPerByte;
                output.Add((byte)((buffer >> bits) & ByteMask));
            }
        }

        data = [.. output];
        return true;
    }
}
