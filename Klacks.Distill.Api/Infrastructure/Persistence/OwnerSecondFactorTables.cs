// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The second factor in the database (login design §7.1): the table <c>owner_recovery_code</c> and the rules the database keeps on the
/// authenticator columns of <c>owner_account</c>: the protected secret, the enrolment time and the last accepted step are set or cleared
/// together (a last step only with a secret), so an unconfirmed or half-cleared authenticator cannot exist.
/// </summary>
public static class OwnerSecondFactorTables
{
    public const string RecoveryCodeTable = "owner_recovery_code";
    public const string RecoveryCodeOwnerIndexName = "ix_owner_recovery_code_owner_id";
    public const string OwnerTotpName = "ck_owner_account_totp";

    public static string OwnerTotp { get; } =
        "(protected_totp_secret IS NULL AND totp_enrolled_utc IS NULL AND totp_last_step IS NULL) "
        + "OR (protected_totp_secret IS NOT NULL AND totp_enrolled_utc IS NOT NULL)";
}
