// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

[TestFixture]
public class NoSendCodeGuardTests
{
    private static readonly string[] ForbiddenTokens =
    [
        "SmtpClient",
        "MailKit.Net.Smtp",
        "System.Net.Mail",
        "FolderAccess.ReadWrite",
        "AddFlagsAsync",
        "SetFlagsAsync",
        "RemoveFlagsAsync",
        "MoveToAsync",
        "AppendAsync",
        "ExpungeAsync",
    ];

    [Test]
    public void No_api_source_file_references_mail_send_or_mailbox_write_code()
    {
        var offenders = RepositoryPaths.ApiSourceFiles()
            .SelectMany(path => FindForbiddenTokens(File.ReadAllText(path))
                .Select(token => $"{RepositoryPaths.Relative(path)}: {token}"))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void The_guard_detects_a_forbidden_token()
    {
        FindForbiddenTokens("using var client = new SmtpClient();").ShouldBe(["SmtpClient"]);
    }

    private static IReadOnlyList<string> FindForbiddenTokens(string source) =>
        ForbiddenTokens.Where(token => source.Contains(token, StringComparison.Ordinal)).ToList();
}
