// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace Klacks.Distill.Api.Application.OwnerNotifications;

/// <summary>
/// What the public name of the owner's bot must look like before it is kept and put into the pairing link: letters, digits and
/// underscores only.
/// </summary>
public static partial class BotUserNameRule
{
    public const string Pattern = @"\A[A-Za-z0-9_]{5,32}\z";

    /// <param name="userName">The name as the service reported it</param>
    public static bool IsValid(string? userName) => userName is not null && Name().IsMatch(userName);

    [GeneratedRegex(Pattern, RegexOptions.CultureInvariant)]
    private static partial Regex Name();
}
