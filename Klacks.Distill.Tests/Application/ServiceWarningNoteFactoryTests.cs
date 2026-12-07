// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The warning note of a forged service mail (design D17, S4 to S6): the owner's German sentence unchanged, the fixed advice, the
/// provider's finding as the reason; no action, no deadline, importance 3, kind Notification, language "und"; English for any
/// language other than German, French and Italian. No model is involved.
/// </summary>
[TestFixture]
public class ServiceWarningNoteFactoryTests
{
    [Test]
    public void The_german_warning_is_the_owners_sentence_with_the_fixed_advice()
    {
        var note = ServiceWarningNoteFactory.Create(KnownServices.GitHubKey, "de");

        note.Topic.ShouldBe("Betrugsversuch: Jemand gibt sich als GitHub aus.");
        note.Gist.ShouldBe("Klick auf keinen Link. Gib nirgends ein Passwort ein. Wenn du unsicher bist, öffne GitHub selbst im Browser.");
        note.Reason.ShouldBe("Dein Mailanbieter hat geprüft: Diese Mail kommt nicht von GitHub, obwohl sie so tut.");
        note.ExpectedAction.ShouldBeNull();
        note.Deadline.ShouldBeNull();
        note.Importance.ShouldBe(3);
        note.Kind.ShouldBe(NoteKind.Notification);
        note.Language.ShouldBe("und");
    }

    [TestCase("en", "Fraud attempt: someone is pretending to be GitHub.")]
    [TestCase("en-GB", "Fraud attempt: someone is pretending to be GitHub.")]
    [TestCase("es", "Fraud attempt: someone is pretending to be GitHub.")]
    [TestCase("fr", "Tentative de fraude : quelqu'un se fait passer pour GitHub.")]
    [TestCase("it", "Tentativo di truffa: qualcuno si spaccia per GitHub.")]
    [TestCase("DE-ch", "Betrugsversuch: Jemand gibt sich als GitHub aus.")]
    public void The_topic_follows_the_note_language(string language, string topic)
    {
        ServiceWarningNoteFactory.Create(KnownServices.GitHubKey, language).Topic.ShouldBe(topic);
    }

    [TestCase(KnownServices.FacebookKey, "de", "Betrugsversuch: Jemand gibt sich als Facebook aus.")]
    [TestCase(KnownServices.InstagramKey, "de", "Betrugsversuch: Jemand gibt sich als Instagram aus.")]
    [TestCase(KnownServices.LinkedInKey, "de", "Betrugsversuch: Jemand gibt sich als LinkedIn aus.")]
    [TestCase(KnownServices.RedditKey, "de", "Betrugsversuch: Jemand gibt sich als Reddit aus.")]
    [TestCase(KnownServices.FacebookKey, "en", "Fraud attempt: someone is pretending to be Facebook.")]
    [TestCase(KnownServices.InstagramKey, "fr", "Tentative de fraude : quelqu'un se fait passer pour Instagram.")]
    [TestCase(KnownServices.LinkedInKey, "it", "Tentativo di truffa: qualcuno si spaccia per LinkedIn.")]
    [TestCase(KnownServices.RedditKey, "en", "Fraud attempt: someone is pretending to be Reddit.")]
    [TestCase(KnownServices.DiscordKey, "de", "Betrugsversuch: Jemand gibt sich als Discord aus.")]
    [TestCase(KnownServices.TikTokKey, "en", "Fraud attempt: someone is pretending to be TikTok.")]
    [TestCase(KnownServices.TeamsKey, "de", "Betrugsversuch: Jemand gibt sich als Teams aus.")]
    [TestCase(KnownServices.TumblrKey, "fr", "Tentative de fraude : quelqu'un se fait passer pour Tumblr.")]
    public void The_topic_names_the_service_from_the_table(string key, string language, string topic)
    {
        ServiceWarningNoteFactory.Create(key, language).Topic.ShouldBe(topic);
    }

    [Test]
    public void The_italian_reason_is_the_settled_wording()
    {
        ServiceWarningNoteFactory.Create(KnownServices.GitHubKey, "it").Reason
            .ShouldBe("Il tuo provider di posta ha verificato: questa mail non viene da GitHub, anche se vuole farlo credere.");
    }

    [Test]
    public void An_unknown_key_is_named_as_it_is()
    {
        ServiceWarningNoteFactory.Create("other", "en").Topic.ShouldBe("Fraud attempt: someone is pretending to be other.");
    }
}
