// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Discourse;
using Klacks.Distill.Api.Infrastructure.HackerNews;
using Klacks.Distill.Api.Infrastructure.Mastodon;
using Klacks.Distill.Api.Infrastructure.Misskey;
using Klacks.Distill.Api.Infrastructure.Network;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// No record that carries untrusted message content prints it: for every record of the domain models, the Slack, Telegram and
/// linked-device infrastructure and the application services with a string property whose name ends in Body, Text, Preview, Context or Gist, the generated
/// <c>ToString()</c> must not contain the property's value (an exception message or a log line built from the record would otherwise
/// carry message text). Boundary: the application's resources (<c>Application.Resources</c>: the note list, the bulk and failed list
/// items and the inputs) are left out on purpose: they are the API's own answers and requests, meant to be returned to the owner, and
/// they are never formatted into a log line. The note a model returned (<c>DistilledNote</c>) is left out for the same reason: it is
/// the note itself. The copied provider files (<c>Domain.Services.Assistant.Providers</c>, <c>Infrastructure.Services.Assistant</c>) may
/// not be edited; they carry the prompt, are never logged as a whole, and are left out with this reason. The assistant's own namespaces
/// (<c>Application.Assistant</c> with its Resources and Skills, <c>Domain.Services.Assistant</c> with the pseudonymisation) are
/// scanned; their model-facing items and results are not API answers to the owner. Because the suffix list below does not see members
/// named Content, Result, Topic or Subject, <c>AssistantToStringGuardTests</c> checks every text member of the assistant's records as
/// well. Record structs are not seen by either guard (none of the assistant's holds text).
/// </summary>
[TestFixture]
public class MessageContentToStringGuardTests
{
    private const string Marker = "message-content-marker-6b1f";
    private const string CloneMethodName = "<Clone>$";
    private const string IdentityId = "1001";
    private const string IdentityAcctMarker = "owner-acct-marker-3c9d";
    private const string IdentityNameMarker = "owner-name-marker-5a2e";

    private static readonly string[] ContentSuffixes = ["Body", "Text", "Preview", "Context", "Gist", "Raw"];

    private static readonly string[] ScannedNamespaces =
    [
        "Klacks.Distill.Api.Domain.Models",
        "Klacks.Distill.Api.Infrastructure.Slack",
        "Klacks.Distill.Api.Infrastructure.Telegram",
        "Klacks.Distill.Api.Application.Services",
        "Klacks.Distill.Api.Infrastructure.LinkedDevices",
        "Klacks.Distill.Api.Infrastructure.Mastodon",
        "Klacks.Distill.Api.Infrastructure.HackerNews",
        "Klacks.Distill.Api.Infrastructure.Discourse",
        "Klacks.Distill.Api.Infrastructure.DiscourseAuthorisation",
        "Klacks.Distill.Api.Infrastructure.Misskey",
        "Klacks.Distill.Api.Application.Assistant",
        "Klacks.Distill.Api.Application.Assistant.Resources",
        "Klacks.Distill.Api.Application.Assistant.Skills",
        "Klacks.Distill.Api.Domain.Services.Assistant",
        "Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization",
    ];

    private static readonly Dictionary<string, string> ExcludedTypes = new(StringComparer.Ordinal)
    {
        ["Klacks.Distill.Api.Domain.Models.DistilledNote"] = "the note itself, stored and returned to the owner",
    };

    [Test]
    public void No_record_prints_message_content_in_its_string_form()
    {
        var records = ContentRecords().ToList();

        var offenders = records.Where(PrintsContent).Select(type => type.FullName).ToList();

        records.ShouldNotBeEmpty();
        offenders.ShouldBeEmpty("Override PrintMembers in these records so that ToString() leaves the message content out.");
    }

    [Test]
    public void The_guard_sees_the_records_that_carry_message_text()
    {
        var names = ContentRecords().Select(type => type.Name).ToList();

        names.ShouldContain("SourceMessage");
        names.ShouldContain("ChatContextLine");
        names.ShouldContain("SlackCandidate");
        names.ShouldContain("SlackMessage");
        names.ShouldContain("SlackSearchMatch");
        names.ShouldContain("TelegramMessageInfo");
        names.ShouldContain("TelegramCandidate");
        names.ShouldContain("AddressedNotification");
        names.ShouldContain("DiscoursePost");
        names.ShouldContain("AssistantNoteItem");
        names.ShouldContain("AssistantKnowledgeResult");
        names.ShouldNotContain("LLMMessage");
    }

    [Test]
    public void A_mastodon_identity_and_the_results_that_hold_it_print_the_account_id_only()
    {
        var identity = new MastodonIdentity(IdentityId, IdentityAcctMarker, IdentityNameMarker);

        var texts = new[]
        {
            identity.ToString(),
            MastodonTokenCheck.Valid(identity).ToString(),
            NetworkCallResult<MastodonIdentity>.Ok(identity).ToString(),
        };

        foreach (var text in texts)
        {
            text.ShouldNotContain(IdentityAcctMarker);
            text.ShouldNotContain(IdentityNameMarker);
        }

        texts[0].ShouldContain(IdentityId);
    }

    [Test]
    public void The_hacker_news_records_print_no_name_title_or_text()
    {
        const string itemId = "7771234567";
        const string candidateId = "8881234567";
        var item = new HackerNewsItem(
            itemId, "story", IdentityNameMarker, null, "<p>" + Marker + "</p>", IdentityAcctMarker, null, [candidateId], false, false);

        var texts = new[]
        {
            item.ToString(),
            NetworkCallResult<HackerNewsItem>.Ok(item).ToString(),
            new HackerNewsUser(IdentityNameMarker, [IdentityId]).ToString(),
            new HackerNewsReplyCandidate(candidateId, item).ToString(),
        };

        foreach (var text in texts)
        {
            text.ShouldNotContain(itemId);
            text.ShouldNotContain(candidateId);
            text.ShouldNotContain(Marker);
            text.ShouldNotContain(IdentityNameMarker);
            text.ShouldNotContain(IdentityAcctMarker);
        }
    }

    [Test]
    public void The_discourse_records_print_no_name_title_text_or_id()
    {
        const string notificationId = "7771234567";
        const string postId = "8881234567";
        const string title = "title-marker-4e8a";
        var notification = new DiscourseNotification(
            notificationId, postId, NetworkNotificationKind.Mention, title, IdentityAcctMarker, DateTime.UnixEpoch);
        var post = new DiscoursePost(postId, IdentityNameMarker, Marker);

        var texts = new[]
        {
            notification.ToString(),
            post.ToString(),
            new DiscourseNotificationPage([notification], [notificationId], 0, true).ToString(),
            new DiscourseCandidate(postId, notification, [notificationId]).ToString(),
            NetworkCallResult<DiscoursePost>.Ok(post).ToString(),
            NetworkCallResult<DiscourseNotificationPage>.Ok(new DiscourseNotificationPage([notification], [notificationId], 0, true)).ToString(),
            new DiscourseIdentity(IdentityId, IdentityNameMarker).ToString(),
        };

        foreach (var text in texts)
        {
            text.ShouldNotContain(notificationId);
            text.ShouldNotContain(postId);
            text.ShouldNotContain(title);
            text.ShouldNotContain(Marker);
            text.ShouldNotContain(IdentityNameMarker);
            text.ShouldNotContain(IdentityAcctMarker);
            text.ShouldNotContain(IdentityId);
        }
    }

    [Test]
    public void The_misskey_records_print_no_name_text_token_or_id()
    {
        const string noteId = "9abcdefghi1";
        const string tokenMarker = "token-marker-8d2c";
        var item = new AddressedNotification(
            noteId, noteId, NetworkNotificationKind.Mention, IdentityNameMarker, IdentityAcctMarker, Marker, DateTime.UnixEpoch, false, null);
        var page = new MisskeyNotificationPage([item], [noteId], 0, 1);
        var answer = new MisskeyCheckAnswer(tokenMarker, IdentityId, IdentityNameMarker);

        var texts = new[]
        {
            item.ToString(),
            page.ToString(),
            new MisskeyChatPage([item], [noteId], 0, 1).ToString(),
            new MisskeyCandidate("note:" + noteId, item, [noteId]).ToString(),
            new MisskeyServerInfo(IdentityNameMarker, "13.14.0").ToString(),
            new MisskeyProbe(MisskeyProbeKind.Ok, IdentityNameMarker).ToString(),
            answer.ToString(),
            NetworkCallResult<MisskeyNotificationPage>.Ok(page).ToString(),
            NetworkCallResult<MisskeyCheckAnswer?>.Ok(answer).ToString(),
        };

        foreach (var text in texts)
        {
            text.ShouldNotContain(noteId);
            text.ShouldNotContain(Marker);
            text.ShouldNotContain(IdentityNameMarker);
            text.ShouldNotContain(IdentityAcctMarker);
            text.ShouldNotContain(tokenMarker);
            text.ShouldNotContain(IdentityId);
        }
    }

    [TestCase(typeof(PrintedRaw), true)]
    [TestCase(typeof(HiddenRaw), false)]
    public void The_guard_catches_a_printed_raw_text_of_a_post(Type sample, bool printed)
    {
        PrintsContent(sample).ShouldBe(printed);
    }

    private static IEnumerable<Type> ContentRecords() =>
        typeof(RenewSlackTokenCommand).Assembly.GetTypes()
            .Where(type => IsRecord(type) && !type.ContainsGenericParameters
                && ScannedNamespaces.Any(scanned => string.Equals(type.Namespace, scanned, StringComparison.Ordinal))
                && !ExcludedTypes.ContainsKey(type.FullName!)
                && ContentProperties(type).Any());

    private static bool PrintsContent(Type type)
    {
        var instance = RuntimeHelpers.GetUninitializedObject(type);
        foreach (var property in ContentProperties(type))
        {
            property.SetValue(instance, Marker);
        }

        return instance.ToString()?.Contains(Marker, StringComparison.Ordinal) == true;
    }

    private static IEnumerable<PropertyInfo> ContentProperties(Type type) =>
        type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(property => property.PropertyType == typeof(string) && property.CanWrite
                && ContentSuffixes.Any(suffix => property.Name.EndsWith(suffix, StringComparison.Ordinal)));

    private static bool IsRecord(Type type) =>
        type.IsClass && type.GetMethod(CloneMethodName, BindingFlags.Instance | BindingFlags.Public) is not null;

    private sealed record PrintedRaw(string Raw);

    private sealed record HiddenRaw(string Raw)
    {
        private bool PrintMembers(StringBuilder builder) => false;
    }
}
