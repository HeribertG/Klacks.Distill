// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// Built-in PostgreSQL functions that EF Core does not translate on its own, mapped in <see cref="DistillDbContext"/>. They run only
/// inside a query on the database; calling them in C# throws. <see cref="Md5"/> is <c>md5(text)</c>: the lowercase hex MD5 of a text.
/// </summary>
public static class PostgresFunctions
{
    public const string Md5Name = "md5";

    public static string Md5(string text) =>
        throw new NotSupportedException($"{nameof(Md5)} runs only inside a database query.");
}
