// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The 202 body of a code that needs the two-step password next: <c>{ "next": "Password" }</c>.
/// </summary>
public sealed record TelegramSignInNext(string Next)
{
    public const string Password = "Password";
}
