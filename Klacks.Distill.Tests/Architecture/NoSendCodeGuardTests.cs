// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

[TestFixture]
public partial class NoSendCodeGuardTests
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
        "chat.postMessage",
        "chat.postEphemeral",
        "chat.update",
        "chat.delete",
        "chat.meMessage",
        "chat.scheduleMessage",
        "conversations.mark",
        "conversations.open",
        "conversations.join",
        "conversations.leave",
        "conversations.invite",
        "conversations.create",
        "conversations.archive",
        "conversations.setTopic",
        "conversations.setPurpose",
        "reactions.add",
        "reactions.remove",
        "files.upload",
        "files.uploadV2",
        "files.delete",
        "files.completeUploadExternal",
        "pins.add",
        "pins.remove",
        "stars.add",
        "reminders.add",
        "users.profile.set",
        "users.setPresence",
        "dnd.setSnooze",
        "Messages_SendMessage",
        "Messages_SendMedia",
        "Messages_SendMultiMedia",
        "Messages_ForwardMessages",
        "Messages_EditMessage",
        "Messages_DeleteMessages",
        "Messages_SaveDraft",
        "Messages_ReadHistory",
        "Channels_ReadHistory",
        "Messages_ReadMentions",
        "Messages_ReadMessageContents",
        "Channels_ReadMessageContents",
        "Messages_ReadReactions",
        "Messages_ReadEncryptedHistory",
        "Messages_ReceivedMessages",
        "Messages_ReceivedQueue",
        "Messages_GetMessagesViews",
        "Messages_SetTyping",
        "Account_UpdateStatus",
        "Account_ResetAuthorization",
        "Auth_SignUp",
        "Upload_GetFile",
        "sendMail",
        "createReply",
        "createForward",
        "notifications/clear",
        "/dismiss",
        "api/v1/markers",
        "api/v1/conversations",
        "/oauth/revoke",
        "oauth/token",
        "api/v1/statuses",
        "api/v1/follow",
        "ycombinator.com/vote",
        "ycombinator.com/comment",
        "ycombinator.com/reply",
        "ycombinator.com/login",
        "hn.algolia.com",
    ];

    private static readonly string[] MastodonWriteFragmentsOfTheDocumentation =
    [
        "notifications/clear", "/dismiss", "api/v1/markers", "api/v1/conversations", "/oauth/revoke", "oauth/token", "api/v1/statuses",
        "api/v1/follow",
    ];

    private static readonly string[] AllowedSlackMethods =
    [
        "auth.test",
        "users.conversations",
        "conversations.history",
        "conversations.replies",
        "search.messages",
        "users.info",
    ];

    private static readonly string[] NonSlackLiteralsOfMethodShape =
    [
        "api.kimi.com",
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

    [Test]
    public void The_mastodon_write_endpoints_of_the_documentation_are_all_forbidden()
    {
        MastodonWriteFragmentsOfTheDocumentation.Where(fragment => !ForbiddenTokens.Contains(fragment)).ShouldBeEmpty();
    }

    [TestCase("const string Path = \"api/v1/notifications/clear\";", "notifications/clear")]
    [TestCase("const string Path = $\"api/v1/notifications/{id}/dismiss\";", "/dismiss")]
    [TestCase("const string Path = \"api/v1/markers\";", "api/v1/markers")]
    [TestCase("const string Path = \"api/v1/conversations\";", "api/v1/conversations")]
    [TestCase("const string Path = \"/oauth/revoke\";", "/oauth/revoke")]
    [TestCase("const string Path = \"/oauth/token\";", "oauth/token")]
    [TestCase("const string Path = \"api/v1/statuses\";", "api/v1/statuses")]
    [TestCase("const string Path = \"api/v1/follow\";", "api/v1/follow")]
    public void The_guard_detects_a_mastodon_write_endpoint(string source, string expected)
    {
        FindForbiddenTokens(source).ShouldContain(expected);
    }

    [TestCase("await client.Messages_ReadHistory(peer, 1);", "Messages_ReadHistory")]
    [TestCase("await client.Account_UpdateStatus(false);", "Account_UpdateStatus")]
    [TestCase("var request = new TL.Methods.Messages_ReceivedMessages();", "Messages_ReceivedMessages")]
    public void The_guard_detects_a_telegram_write_method(string source, string expected)
    {
        FindForbiddenTokens(source).ShouldBe([expected]);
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

    [Test]
    public void Every_slack_method_named_in_the_api_source_is_an_allowed_read_method()
    {
        var offenders = RepositoryPaths.ApiSourceFiles()
            .SelectMany(path => FindSlackMethodsOutsideAllowList(File.ReadAllText(path))
                .Select(method => $"{RepositoryPaths.Relative(path)}: {method}"))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [TestCase("const string Method = \"chat.postMessage\";", "chat.postMessage")]
    [TestCase("Send(\"conversations.mark\", channel);", "conversations.mark")]
    [TestCase("var m = \"admin.users.remove\";", "admin.users.remove")]
    public void The_guard_detects_a_slack_method_outside_the_allow_list(string source, string expected)
    {
        FindSlackMethodsOutsideAllowList(source).ShouldBe([expected]);
    }

    [TestCase("Send(\"im.mark\", channel);", "im.mark")]
    [TestCase("Send(\"mpim.open\", users);", "mpim.open")]
    [TestCase("Send(\"channels.join\", name);", "channels.join")]
    [TestCase("Send(\"groups.leave\", channel);", "groups.leave")]
    public void The_guard_detects_a_legacy_slack_method(string source, string expected)
    {
        FindSlackMethodsOutsideAllowList(source).ShouldBe([expected]);
    }

    [TestCase("var method = \"chat.\" + \"postMessage\";", "chat.")]
    [TestCase("var method = $\"chat.{verb}\";", "chat.")]
    [TestCase("var method = \"x.\" + \"im.\" + suffix;", "im.")]
    [TestCase("const string Prefix = \"conversations.\";", "conversations.")]
    public void The_guard_detects_a_method_family_prefix_meant_to_be_completed_at_run_time(string source, string expected)
    {
        FindSlackMethodsOutsideAllowList(source).ShouldBe([expected]);
    }

    [Test]
    public void A_sentence_that_ends_with_a_family_word_is_not_a_method_prefix()
    {
        FindSlackMethodsOutsideAllowList("Log(\"Synced the team.\"); Log(\"Read the files.\"); Log(\"No new users.\");").ShouldBeEmpty();
    }

    [Test]
    public void The_guard_accepts_the_read_methods_and_ignores_member_access()
    {
        FindSlackMethodsOutsideAllowList("const string A = \"conversations.history\"; var b = search.Split(' ');").ShouldBeEmpty();
    }

    [Test]
    public void Only_the_exact_non_slack_host_literal_is_exempt()
    {
        FindSlackMethodsOutsideAllowList("Contains(\"api.kimi.com\"); Send(\"chat.postMessage\"); Get(\"api.kimi.com.evil\");")
            .ShouldBe(["chat.postMessage", "api.kimi.com.evil"]);
    }

    private static IReadOnlyList<string> FindSlackMethodsOutsideAllowList(string source) =>
        SlackMethodLiteral().Matches(source)
            .Select(match => match.Groups["method"].Value)
            .Where(method => !AllowedSlackMethods.Contains(method, StringComparer.Ordinal)
                && !NonSlackLiteralsOfMethodShape.Contains(method, StringComparer.Ordinal))
            .Concat(SlackMethodPrefixLiteral().Matches(source).Select(match => match.Groups["method"].Value))
            .ToList();

    private const string SlackMethodFamilies =
        "(?:admin|api|apps|assistant|auth|bookmarks|bots|calls|canvases|channels|chat|conversations|dialog|dnd|emoji|files|functions"
        + "|groups|im|migration|mpim|oauth|openid|pins|reactions|reminders|rtm|search|stars|team|tooling|usergroups|users|views|workflows)";

    [GeneratedRegex("\"(?<method>" + SlackMethodFamilies + "\\.[A-Za-z][A-Za-z.]*)\"")]
    private static partial Regex SlackMethodLiteral();

    [GeneratedRegex("(?<=[\".])(?<method>" + SlackMethodFamilies + "\\.)(?=[\"{])")]
    private static partial Regex SlackMethodPrefixLiteral();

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
