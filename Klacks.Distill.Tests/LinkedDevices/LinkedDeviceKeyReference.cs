// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;

namespace Klacks.Distill.Tests.LinkedDevices;

/// <summary>
/// The reference implementation of the contract's keyed id (section 6): the first 26 characters of base32 (RFC 4648, upper case, no
/// padding) of HMAC-SHA256(idKey, UTF-8(network + ":" + canonicalId)). Only the helper hashes ids; this copy makes test data and is
/// pinned against <c>docs/helper-contract/id-key-vectors.json</c>.
/// </summary>
internal static class LinkedDeviceKeyReference
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int KeyLength = 26;
    private const int BitsPerCharacter = 5;
    private const int BitsPerByte = 8;
    private const int CharacterMask = 31;

    internal static string Compute(byte[] idKey, string network, string canonicalId)
    {
        var mac = HMACSHA256.HashData(idKey, Encoding.UTF8.GetBytes(network + ":" + canonicalId));
        var builder = new StringBuilder();
        var buffer = 0;
        var bits = 0;
        foreach (var value in mac)
        {
            buffer = (buffer << BitsPerByte) | value;
            bits += BitsPerByte;
            while (bits >= BitsPerCharacter && builder.Length < KeyLength)
            {
                builder.Append(Alphabet[(buffer >> (bits - BitsPerCharacter)) & CharacterMask]);
                bits -= BitsPerCharacter;
            }
        }

        return builder.ToString();
    }
}
