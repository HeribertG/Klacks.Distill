// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The SQL of a check constraint that keeps a stored enum column to the values of its enum, shared by every table with such columns.
/// </summary>
public static class EnumCheckSql
{
    /// <param name="column">The column the enum is stored in as a number</param>
    /// <returns>For example <c>kind IN (0, 1, 2)</c></returns>
    public static string InRange<TEnum>(string column) where TEnum : struct, Enum =>
        $"{column} IN ({string.Join(", ", Enum.GetValues<TEnum>().Select(value => Convert.ToInt16(value)))})";
}
