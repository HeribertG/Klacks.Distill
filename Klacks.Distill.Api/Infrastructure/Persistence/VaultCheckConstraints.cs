// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The rules the database keeps on the three vault tables, so a broken handler can never store a weak or malformed vault: the vault is
/// the single row; its key material is all there (with the allowed iterations and the exact byte lengths) exactly when a key version
/// exists; a pairing code has a hash and an expiry together and at most the allowed wrong attempts; an entry's service key is listed, a
/// reserved entry (version 0) has no ciphertext and a stored one has a 12-byte nonce and a ciphertext within the size range; a device has
/// a name of one to sixty characters and a chrome-extension origin.
/// </summary>
public static class VaultCheckConstraints
{
    public const string TableVault = "channel_vault";
    public const string TableEntry = "vault_entry";
    public const string TableDevice = "vault_device";

    public const string EntryServiceKeyIndexName = "ix_vault_entry_service_key";
    public const string DeviceTokenHashIndexName = "ix_vault_device_token_hash";

    public const string VaultSingleRowName = "ck_channel_vault_single_row";
    public const string VaultKeyMaterialName = "ck_channel_vault_key_material";
    public const string VaultPairingCodeName = "ck_channel_vault_pairing_code";
    public const string EntryServiceKeyName = "ck_vault_entry_service_key";
    public const string EntryCiphertextName = "ck_vault_entry_ciphertext";
    public const string DeviceNameName = "ck_vault_device_name";
    public const string DeviceOriginName = "ck_vault_device_origin";

    public static string VaultSingleRow { get; } = $"id = {SingleRowIds.ChannelVault}";

    public static string VaultKeyMaterial { get; } =
        "(key_version = 0 AND kdf_iterations IS NULL AND kdf_salt IS NULL AND wrap_iv IS NULL AND wrapped_key IS NULL) OR "
        + $"(key_version > 0 AND kdf_iterations IS NOT NULL AND kdf_iterations BETWEEN {VaultDefaults.MinKdfIterations} AND {VaultDefaults.MaxKdfIterations} "
        + $"AND kdf_salt IS NOT NULL AND octet_length(kdf_salt) = {VaultDefaults.SaltBytes} "
        + $"AND wrap_iv IS NOT NULL AND octet_length(wrap_iv) = {VaultDefaults.IvBytes} "
        + $"AND wrapped_key IS NOT NULL AND octet_length(wrapped_key) = {VaultDefaults.WrappedKeyBytes})";

    public static string VaultPairingCode { get; } =
        $"(pairing_code_hash IS NULL) = (pairing_code_expires_utc IS NULL) AND pairing_code_failures BETWEEN 0 AND {VaultDefaults.MaxPairingFailures}";

    public static string EntryServiceKey { get; } =
        $"service_key IN ({string.Join(", ", VaultServiceKeys.All.Select(key => $"'{key}'"))})";

    public static string EntryCiphertext { get; } =
        "(version = 0 AND iv IS NULL AND ciphertext IS NULL) OR "
        + $"(version > 0 AND iv IS NOT NULL AND octet_length(iv) = {VaultDefaults.IvBytes} "
        + $"AND ciphertext IS NOT NULL AND octet_length(ciphertext) BETWEEN {VaultDefaults.MinEntryCiphertextBytes} AND {VaultDefaults.MaxEntryCiphertextBytes})";

    public static string DeviceName { get; } = $"char_length(name) BETWEEN 1 AND {VaultDefaults.DeviceNameLength}";

    public static string DeviceOrigin { get; } = "origin ~ '^chrome-extension://[a-p]{32}$'";
}
