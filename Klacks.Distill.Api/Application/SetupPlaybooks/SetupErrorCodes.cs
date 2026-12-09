// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// How an error is written in a setup playbook and in a run: the enum type and its value with a dot between them, and for an account
/// status the class of the constants and the constant's name.
/// </summary>
public static class SetupErrorCodes
{
    public const string Separator = ".";

    public static string AuthenticationFailed { get; } = Of(SourceConnectionTestKind.AuthenticationFailed);

    public static string SignInHalted { get; } = Of(SourceConnectionTestKind.SignInHalted);

    public static string Of<TEnum>(TEnum value) where TEnum : struct, Enum => typeof(TEnum).Name + Separator + value;

    public static string OfAccountError(string constantName) => nameof(SourceAccountErrors) + Separator + constantName;
}
