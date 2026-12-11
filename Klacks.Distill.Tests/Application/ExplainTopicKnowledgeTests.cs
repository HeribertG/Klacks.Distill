// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Tests.Architecture;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The explain icons of the web interface: every topic of the interface names a knowledge nugget the assistant really has, and the
/// nuggets that answer the icons say what the owner decided (the own application ids, the explain icon itself, the passes).
/// </summary>
[TestFixture]
public class ExplainTopicKnowledgeTests
{
    private const string German = "de";
    private const string AskLabelKey = "common.explanation.ask-assistant";
    private const string MicrosoftQuestionKey = "assistant.explain.microsoft-app-id";
    private const int MinimumTopics = 30;
    private static readonly Regex KnowledgeName = new(@"knowledge:\s*'([a-z_]+)'", RegexOptions.CultureInvariant);

    private readonly DistillKnowledgeCatalogue _knowledge = new();

    [Test]
    public void Every_topic_of_the_explain_icons_names_a_knowledge_nugget()
    {
        var source = File.ReadAllText(RepositoryPaths.UiAppFile("domain", "constants", "explain-topics.constants.ts"));
        var names = KnowledgeName.Matches(source).Select(match => match.Groups[1].Value).ToList();

        names.Count.ShouldBeGreaterThanOrEqualTo(MinimumTopics);
        names.Where(name => !_knowledge.TryParse(name, out _)).ShouldBeEmpty();
    }

    [Test]
    public void The_own_application_ids_nugget_separates_the_optional_microsoft_id_from_the_required_accesses()
    {
        var text = _knowledge.Read(DistillKnowledgeTopic.OwnApplicationIds);

        text.ShouldContain("Erweitert");
        text.ShouldContain("Eigene Anwendungs-ID");
        text.ShouldContain("Most owners never need an own id");
        text.ShouldContain("Standard verwenden");
        text.ShouldContain("every Microsoft mailbox has to sign in again");
        text.ShouldContain("Telegram: api_id and api_hash (required)");
        text.ShouldContain("Distill ships none");
        text.ShouldContain("Slack: an own small app (required)");
        text.ShouldContain("Never pass the two values on");
        text.ShouldContain("never asks for an id, a hash, a token or a code");
    }

    [Test]
    public void The_explain_icon_nugget_quotes_the_tooltip_and_a_question_as_the_german_ui_has_them()
    {
        using var german = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.UiI18nFile(German)));
        var label = german.RootElement.GetProperty(AskLabelKey).GetString()!;
        var question = german.RootElement.GetProperty(MicrosoftQuestionKey).GetString()!;
        var text = _knowledge.Read(DistillKnowledgeTopic.ExplainButton);

        text.ShouldContain(label, Case.Sensitive);
        text.ShouldContain(question, Case.Sensitive);
        text.ShouldContain("never a value of a field");
        text.ShouldContain("above an open dialog");
    }

    [TestCase("profile.pending-changes.banner-title")]
    [TestCase("profile.pending-changes.not-me")]
    [TestCase("login.cancel-pending.title")]
    [TestCase("notifications.alerts-missing.title")]
    [TestCase("profile.pending-changes.notice.title")]
    [TestCase("profile.pending-changes.notice.not-you")]
    [TestCase("profile.pending-changes.notice.confirm")]
    public void The_announced_changes_nugget_quotes_the_german_ui(string key)
    {
        using var german = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.UiI18nFile(German)));
        var label = german.RootElement.GetProperty(key).GetString()!.TrimEnd('.');

        _knowledge.Read(DistillKnowledgeTopic.AnnouncedChanges).ShouldContain(label, Case.Sensitive);
    }

    [Test]
    public void The_announced_changes_nugget_says_why_the_sign_in_page_has_no_cancel_and_where_the_link_goes()
    {
        var text = _knowledge.Read(DistillKnowledgeTopic.AnnouncedChanges);

        text.ShouldContain("A normal sign-in already cancels");
        text.ShouldContain(OwnerNotificationRules.CancelChangesPath, Case.Sensitive);
        text.ShouldContain("15 minutes");
        text.ShouldContain("security alert");
    }

    [Test]
    public void The_page_the_security_alerts_link_to_is_a_route_of_the_web_interface()
    {
        var source = File.ReadAllText(RepositoryPaths.UiAppFile("domain", "constants", "app-paths.constants.ts"));

        source.ShouldContain($"CANCEL_CHANGES: '{OwnerNotificationRules.CancelChangesPath.TrimStart(OwnerNotificationRules.UrlPathSeparator)}'");
    }

    [Test]
    public void The_passes_nugget_names_the_first_read_and_the_given_up_messages()
    {
        var text = _knowledge.Read(DistillKnowledgeTopic.ReadingPasses);

        text.ShouldContain("Jetzt abrufen");
        text.ShouldContain("at most 50 messages from the 7 days before connecting");
        text.ShouldContain("failed in three passes in a row");
        text.ShouldContain("UID");
    }
}
