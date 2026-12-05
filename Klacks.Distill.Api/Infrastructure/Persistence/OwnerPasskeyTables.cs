// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The table <c>owner_passkey</c> (login design §5) and the rules the database keeps on it: a credential id of 1 to
/// <see cref="PasskeyDefaults.CredentialIdMaxBytes"/> bytes (unique), a counter that is not negative, a label that is not empty and
/// transports from the closed flag list only.
/// </summary>
public static class OwnerPasskeyTables
{
    public const string Table = "owner_passkey";
    public const string CredentialIdIndexName = "ix_owner_passkey_credential_id";
    public const string OwnerIndexName = "ix_owner_passkey_owner_id";
    public const string ValuesName = "ck_owner_passkey_values";
    public const string AaGuidColumn = "aaguid";

    private static readonly int AllTransports = Enum.GetValues<PasskeyTransports>().Aggregate(0, (all, flag) => all | (int)flag);

    public static string Values { get; } =
        "octet_length(credential_id) BETWEEN 1 AND " + PasskeyDefaults.CredentialIdMaxBytes.ToString(CultureInfo.InvariantCulture)
        + " AND sign_count >= 0 AND char_length(label) > 0 AND transports >= 0 AND transports <= "
        + AllTransports.ToString(CultureInfo.InvariantCulture);
}
