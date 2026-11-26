// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

[TestFixture]
public class NoSendCodeGuardTests
{
    private const string MailKitMarker = "MailKit";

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

    private static readonly string[] ForbiddenImapWriteMembers =
    [
        "StoreAsync",
        "CopyToAsync",
        "DeleteAsync",
        "CreateAsync",
        "RenameAsync",
        "SubscribeAsync",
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

    [TestCase("StoreAsync")]
    [TestCase("CopyToAsync")]
    [TestCase("DeleteAsync")]
    [TestCase("CreateAsync")]
    [TestCase("RenameAsync")]
    [TestCase("SubscribeAsync")]
    public void The_guard_detects_an_imap_write_member_in_a_file_that_uses_mailkit(string member)
    {
        FindForbiddenTokens($"using MailKit.Net.Imap;\nawait folder.{member}(uid, flags);").ShouldBe([member]);
    }

    [Test]
    public void The_imap_write_members_are_only_forbidden_in_files_that_reference_mailkit()
    {
        FindForbiddenTokens("await stream.CopyToAsync(target);").ShouldBeEmpty();
    }

    private static IReadOnlyList<string> FindForbiddenTokens(string source)
    {
        var tokens = ForbiddenTokens.AsEnumerable();
        if (source.Contains(MailKitMarker, StringComparison.Ordinal))
        {
            tokens = tokens.Concat(ForbiddenImapWriteMembers);
        }

        return tokens.Where(token => source.Contains(token, StringComparison.Ordinal)).ToList();
    }
}
