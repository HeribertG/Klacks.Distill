// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// Every error an owner can see while setting up or running a channel, counted from the enums of the server: the kinds of the
/// connection test, the results of starting and completing the Microsoft sign-in, the results of starting a link, the reasons a
/// link failed, and the account status constants. <see cref="NotErrors"/> is the exact list of values that are no errors;
/// <see cref="Errors"/> is everything else, and each of them needs an explanation (<see cref="SetupExplanationKeys"/>).
/// </summary>
public static class SetupErrorUniverse
{
    public static IReadOnlyList<string> NotErrors { get; } =
    [
        SetupErrorCodes.Of(SourceConnectionTestKind.Connected),
        SetupErrorCodes.Of(StartMicrosoftSignInResult.Started),
        SetupErrorCodes.Of(CompleteMicrosoftSignInResult.Completed),
        SetupErrorCodes.Of(CompleteMicrosoftSignInResult.Pending),
        SetupErrorCodes.Of(StartLinkResult.Started),
    ];

    public static IReadOnlyList<string> All { get; } =
    [
        .. CodesOf<SourceConnectionTestKind>(),
        .. CodesOf<StartMicrosoftSignInResult>(),
        .. CodesOf<CompleteMicrosoftSignInResult>(),
        .. CodesOf<StartLinkResult>(),
        .. CodesOf<LinkFailureReason>(),
        .. typeof(SourceAccountErrors).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => SetupErrorCodes.OfAccountError(field.Name)),
    ];

    public static IReadOnlyList<string> Errors { get; } = [.. All.Except(NotErrors, StringComparer.Ordinal)];

    private static IEnumerable<string> CodesOf<TEnum>() where TEnum : struct, Enum =>
        Enum.GetValues<TEnum>().Select(SetupErrorCodes.Of);
}
