// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The rules the database keeps on the table of the owner's own Microsoft application id: it is the single row, and the id is
/// neither empty nor longer than the options accept.
/// </summary>
public static class MicrosoftSignInCheckConstraints
{
    public const string TableSetting = "microsoft_sign_in_setting";
    public const string SettingSingleRowName = "ck_microsoft_sign_in_setting_single_row";
    public const string SettingClientIdName = "ck_microsoft_sign_in_setting_client_id";

    public static string SettingSingleRow { get; } = $"id = {SingleRowIds.MicrosoftSignInSetting}";

    public static string SettingClientId { get; } = $"char_length(client_id) BETWEEN 1 AND {FieldLimits.MicrosoftClientIdLength}";
}
