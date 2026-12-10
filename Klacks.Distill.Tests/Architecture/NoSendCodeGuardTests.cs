// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

[TestFixture]
public partial class NoSendCodeGuardTests
{
    private const string OwnerNotificationContractFile = "Infrastructure/OwnerNotifications/TelegramBotApiContract.cs";
    private const string BotSendMethod = "sendMessage";
    private const string BotApiBaseAddress = "https://api.telegram.org";

    private static readonly string[] BotApiWriteTokens =
    [
        "sendMessage", "sendPhoto", "sendDocument", "sendAudio", "sendVoice", "sendVideo", "sendSticker", "sendLocation",
        "sendContact", "sendPoll", "sendDice", "sendChatAction", "sendMediaGroup", "forwardMessage", "copyMessage",
        "editMessageText", "editMessageCaption", "deleteMessage", "setWebhook", "deleteWebhook", "answerCallbackQuery",
        "setMyCommands", "pinChatMessage", "https://api.telegram.org",
    ];

    private static readonly string[] MisskeyForbiddenTokens =
    [
        "user-timeline", "room-timeline", "read-all", "mark-all-as-read", "notifications/flush", "read-announcement", "revoke-token",
        "gen-token", "excludeTypes", "\"api/i\"",
    ];

    private static readonly IReadOnlyDictionary<string, string[]> AllowedSendSites = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        [OwnerNotificationContractFile] = [BotSendMethod, BotApiBaseAddress],
    };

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
        "mark_read",
        "mark-read",
        "user-api-key/revoke",
        "Discourse-Present",
        "user_api_key=",
        .. MisskeyForbiddenTokens,
        .. BotApiWriteTokens,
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
        "conversations.info",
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
        "ReplaceAsync",
        "AddFlags",
        "SetFlags",
        "RemoveFlags",
        "AddLabels",
        "SetLabels",
        "RemoveLabels",
        ".Store(",
        ".Expunge(",
        ".MoveTo(",
        ".CopyTo(",
        ".Append(",
        ".Replace(",
        ".Delete(",
        ".Create(",
        ".Rename(",
        ".Subscribe(",
    ];

    [Test]
    public void No_api_source_file_references_mail_send_or_mailbox_write_code()
    {
        var offenders = RepositoryPaths.ApiSourceFiles()
            .SelectMany(path => FindForbiddenTokens(File.ReadAllText(path), RepositoryPaths.Relative(path))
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
    public void Exactly_one_file_may_name_the_bot_send_method()
    {
        AllowedSendSites.Keys.ShouldBe([OwnerNotificationContractFile]);
        AllowedSendSites[OwnerNotificationContractFile].ShouldBe([BotSendMethod, BotApiBaseAddress], ignoreOrder: true);

        var source = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), OwnerNotificationContractFile));
        AllowedSendSites[OwnerNotificationContractFile].Where(token => !source.Contains(token, StringComparison.Ordinal)).ShouldBeEmpty(
            "An allowance the file no longer needs must be removed from AllowedSendSites.");

        var namingFiles = RepositoryPaths.ApiSourceFiles()
            .Where(path => File.ReadAllText(path).Contains(BotSendMethod, StringComparison.Ordinal))
            .Select(path => RepositoryPaths.Relative(path).Replace('\\', '/'))
            .ToList();
        namingFiles.ShouldBe([OwnerNotificationContractFile]);
    }

    [Test]
    public void The_allowed_file_names_send_message_exactly_once()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), OwnerNotificationContractFile));

        Regex.Matches(source, Regex.Escape(BotSendMethod)).Count.ShouldBe(1);
        Regex.Matches(source, Regex.Escape(BotApiBaseAddress)).Count.ShouldBe(1);
        BotApiWriteTokens.Where(token => token != BotSendMethod && token != BotApiBaseAddress
            && source.Contains(token, StringComparison.Ordinal)).ShouldBeEmpty();
    }

    [TestCase("const string M = \"sendPhoto\";", OwnerNotificationContractFile, "sendPhoto")]
    [TestCase("const string M = \"deleteWebhook\";", OwnerNotificationContractFile, "deleteWebhook")]
    [TestCase("const string M = \"sendMessage\";", "Infrastructure/OwnerNotifications/TelegramBotNotificationChannel.cs", "sendMessage")]
    [TestCase("/// <summary>Calls sendMessage.</summary>", "Application/OwnerNotifications/OwnerNotificationDispatcher.cs", "sendMessage")]
    [TestCase("const string M = \"sendMessage\";", "Infrastructure/Telegram/TelegramReader.cs", "sendMessage")]
    [TestCase("const string U = \"https://api.telegram.org/bot\";", "Infrastructure/OwnerNotifications/Other.cs", "https://api.telegram.org")]
    [TestCase("const string U = \"https://api.telegram.org/bot\";", "Infrastructure\\OwnerNotifications\\TelegramBotApiContract.cs.bak", "https://api.telegram.org")]
    public void The_guard_detects_a_bot_write_method_outside_the_allowed_file(string source, string relativePath, string expected)
    {
        FindForbiddenTokens(source, relativePath).ShouldBe([expected]);
    }

    [Test]
    public void The_allowed_file_may_name_only_its_two_tokens_also_with_windows_separators()
    {
        const string source = "const string A = \"sendMessage\"; const string B = \"https://api.telegram.org/bot\";";

        FindForbiddenTokens(source, OwnerNotificationContractFile).ShouldBeEmpty();
        FindForbiddenTokens(source, OwnerNotificationContractFile.Replace('/', '\\')).ShouldBeEmpty();
    }

    [Test]
    public void The_bot_base_url_is_not_seen_as_a_slack_method()
    {
        FindSlackMethodsOutsideAllowList(File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), OwnerNotificationContractFile)))
            .ShouldBeEmpty();
        FindSlackMethodsOutsideAllowList("public const string BaseUrl = \"https://api.telegram.org/bot\";").ShouldBeEmpty();
    }

    [Test]
    public void A_bare_telegram_host_literal_is_still_reported()
    {
        FindSlackMethodsOutsideAllowList("const string Host = \"api.telegram.org\";").ShouldBe(["api.telegram.org"]);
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

    [TestCase("const string Path = \"notifications/mark_read\";", "mark_read")]
    [TestCase("const string Path = \"notifications/mark-read\";", "mark-read")]
    [TestCase("const string Path = \"user-api-key/revoke\";", "user-api-key/revoke")]
    [TestCase("request.Headers.Add(\"Discourse-Present\", \"true\");", "Discourse-Present")]
    [TestCase("var query = \"user_api_key=\" + key;", "user_api_key=")]
    public void The_guard_detects_a_discourse_write_endpoint_or_a_key_in_an_address(string source, string expected)
    {
        FindForbiddenTokens(source).ShouldBe([expected]);
    }

    [TestCase("const string Path = \"api/chat/messages/user-timeline\";", "user-timeline")]
    [TestCase("const string Path = \"api/chat/messages/room-timeline\";", "room-timeline")]
    [TestCase("const string Path = \"api/chat/read-all\";", "read-all")]
    [TestCase("const string Path = \"api/notifications/mark-all-as-read\";", "mark-all-as-read")]
    [TestCase("const string Path = \"api/notifications/flush\";", "notifications/flush")]
    [TestCase("const string Path = \"api/i/read-announcement\";", "read-announcement")]
    [TestCase("const string Path = \"api/i/revoke-token\";", "revoke-token")]
    [TestCase("const string Path = \"api/miauth/gen-token\";", "gen-token")]
    [TestCase("const string Field = \"excludeTypes\";", "excludeTypes")]
    [TestCase("const string Path = \"api/i\";", "\"api/i\"")]
    public void The_guard_detects_a_misskey_endpoint_that_changes_state_or_the_profile_route(string source, string expected)
    {
        FindForbiddenTokens(source).ShouldBe([expected]);
    }

    [Test]
    public void The_guard_lets_the_allowed_misskey_routes_pass()
    {
        FindForbiddenTokens("\"api/i/notifications\" \"api/chat/history\" \"api/notes/show\" \"api/chat/messages/show\" \"api/meta\" \"includeTypes\"")
            .ShouldBeEmpty();
    }

    [Test]
    public void The_misskey_state_changing_routes_of_the_plan_are_all_forbidden()
    {
        MisskeyForbiddenTokens.Where(token => !ForbiddenTokens.Contains(token)).ShouldBeEmpty();
        MisskeyForbiddenTokens.Length.ShouldBe(10);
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

    [TestCase("folder.AddFlags(uids, MessageFlags.Seen, true);", "AddFlags")]
    [TestCase("folder.SetFlags(uids, MessageFlags.Seen, true);", "SetFlags")]
    [TestCase("folder.RemoveFlags(uids, MessageFlags.Seen, true);", "RemoveFlags")]
    [TestCase("folder.Store(uids, request);", ".Store(")]
    [TestCase("folder.Expunge();", ".Expunge(")]
    [TestCase("folder.MoveTo(uid, trash);", ".MoveTo(")]
    [TestCase("folder.CopyTo(uid, trash);", ".CopyTo(")]
    [TestCase("folder.Append(message);", ".Append(")]
    [TestCase("await folder.ReplaceAsync(uid, message);", "ReplaceAsync")]
    [TestCase("folder.Replace(uid, message);", ".Replace(")]
    [TestCase("folder.AddLabels(uids, labels, true);", "AddLabels")]
    [TestCase("folder.SetLabels(uids, labels, true);", "SetLabels")]
    [TestCase("folder.RemoveLabels(uids, labels, true);", "RemoveLabels")]
    [TestCase("folder.Delete();", ".Delete(")]
    [TestCase("folder.Create(name, true);", ".Create(")]
    [TestCase("folder.Rename(parent, name);", ".Rename(")]
    [TestCase("folder.Subscribe();", ".Subscribe(")]
    public void The_synchronous_and_label_writes_of_mailkit_are_forbidden_too(string line, string token)
    {
        FindForbiddenTokens("using MailKit;\n" + line).ShouldContain(token);
    }

    [TestCase("Infrastructure/Mail/ImapConnectionTester.cs")]
    [TestCase("Infrastructure\\Mail\\ImapConnectionTester.cs")]
    public void A_write_in_the_mail_folder_is_found_without_a_mailkit_using(string relativePath)
    {
        FindForbiddenTokens("session.Folder.Expunge();", relativePath).ShouldBe([".Expunge("]);
    }

    [TestCase("internal static void Drop(ImapFolderSession session) => session.Folder.Expunge();")]
    [TestCase("internal static void Drop(IMailFolder folder) => folder.Expunge();")]
    public void A_write_in_a_file_that_names_the_folder_session_or_the_folder_type_is_found_anywhere(string source)
    {
        FindForbiddenTokens(source, "Infrastructure/Other/Probe.cs").ShouldBe([".Expunge("]);
    }

    [Test]
    public void The_message_mapper_may_append_to_its_string_builder_only_while_it_names_no_mailkit_type()
    {
        FindForbiddenTokens("builder.Append(text);", MailCodeFiles.MessageMapperFile).ShouldBeEmpty();
        FindForbiddenTokens("builder.Append(text);", "Infrastructure/Mail/Other.cs").ShouldBe([".Append("]);
        FindForbiddenTokens("using MailKit;\nbuilder.Append(text);", MailCodeFiles.MessageMapperFile).ShouldBe([".Append("]);
    }

    [Test]
    public void The_string_builder_allowance_is_still_needed()
    {
        MailCodeFiles.NonMailKitMembers.Keys.ShouldBe([MailCodeFiles.MessageMapperFile]);
        var source = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), MailCodeFiles.MessageMapperFile));

        source.ShouldContain(
            $".{MailCodeFiles.AppendMember}(", customMessage: "An allowance the file no longer needs must be removed from MailCodeFiles.");
        MailCodeFiles.NamesAMarker(source).ShouldBeFalse();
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

    private static IReadOnlyList<string> FindForbiddenTokens(string source) => FindForbiddenTokens(source, string.Empty);

    private static IReadOnlyList<string> FindForbiddenTokens(string source, string relativePath)
    {
        var allowed = AllowedSendSites.TryGetValue(relativePath.Replace('\\', '/'), out var sites) ? sites : [];
        var tokens = ForbiddenTokens.Where(token => !allowed.Contains(token, StringComparer.Ordinal));
        if (MailCodeFiles.IsMailCode(relativePath, source))
        {
            var allowedMembers = MailCodeFiles.AllowedNonMailKitMembers(relativePath, source).Select(member => $".{member}(").ToList();
            tokens = tokens.Concat(ForbiddenImapWriteMembers.Where(token => !allowedMembers.Contains(token, StringComparer.Ordinal)));
        }

        return tokens.Where(token => source.Contains(token, StringComparison.Ordinal)).ToList();
    }
}
