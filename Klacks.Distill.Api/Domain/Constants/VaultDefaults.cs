// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The fixed numbers and words of the channel vault: the one key derivation the extension may use and its allowed range of iterations
/// (OWASP floor 600,000; the extension's default is 1,000,000), the byte lengths of salt, AES-GCM nonce and wrapped vault key (32-byte
/// key plus 16-byte tag), the size range of one entry's ciphertext, how many entries and active browsers a vault may have, the shape of
/// a device token and of a pairing code (Crockford Base32 without I, L, O, U), how long a code lives and after how many wrong attempts
/// it is burnt, how often the last use of a device is written, and the lengths of a device name, a stored extension origin and a service
/// key.
/// </summary>
public static class VaultDefaults
{
    public const string KdfAlgorithm = "PBKDF2-SHA256";
    public const int MinKdfIterations = 600_000;
    public const int MaxKdfIterations = 10_000_000;
    public const int SaltBytes = 16;
    public const int IvBytes = 12;
    public const int WrappedKeyBytes = 48;
    public const int MinEntryCiphertextBytes = 17;
    public const int MaxEntryCiphertextBytes = 4096;
    public const int MaxEntries = 100;
    public const int MaxActiveDevices = 10;
    public const int DeviceNameLength = 60;
    public const int DeviceTokenRandomBytes = 32;
    public const string DeviceTokenPrefix = "distill_vault_";
    public const int TokenHashLength = 64;
    public const string DeviceIdGuidFormat = "D";
    public const int PairingCodeLength = 8;
    public const int PairingCodeGroupLength = 4;
    public const int PairingCodeInputLength = 32;
    public const char PairingCodeSeparator = '-';
    public const string PairingCodeAlphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    public const int PairingCodeLifetimeMinutes = 10;
    public const int MaxPairingFailures = 5;
    public const int LastUsedWriteIntervalSeconds = 60;
    public const int ExtensionOriginLength = 51;
    public const int ServiceKeyLength = 32;
}
