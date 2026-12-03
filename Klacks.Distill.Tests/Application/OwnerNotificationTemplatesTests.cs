// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Tests.Architecture;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The fixed message texts and how a message is put together: every language has every text, the only placeholder is a single
/// <c>{0}</c> where the plan has one, German follows the Swiss rules (du, no sharp s), every message starts with Distill, only kinds with
/// a count get a line and in a fixed order, the link line uses the validated base, an unknown language falls back to German, and
/// only the templates construct the message type.
/// </summary>
[TestFixture]
public class OwnerNotificationTemplatesTests
{
    private const string Placeholder = "{0}";
    private const string BraceGroup = @"\{[^}]*\}";
    private const string SharpS = "ß";
    private const string FormalAddress = @"\b(Sie|Ihnen|Ihr|Ihre|Ihren|Ihrem|Ihrer|Ihres)\b";
    private const string Brand = "Distill";
    private const string TemplatesFile = "OwnerNotificationTemplates.cs";
    private const string TextConstructor = "new OwnerNotificationText(";
    private const string Base = "https://distill.example.test";
    private const string BaseWithSlash = "https://distill.example.test/";
    private const string DashboardLink = "https://distill.example.test/dashboard";

    private static readonly string[] Languages = ["de", "en", "fr", "it"];

    private static readonly Dictionary<OwnerNotificationKind, int> AllKinds = new()
    {
        [OwnerNotificationKind.DeadlineSoon] = 3,
        [OwnerNotificationKind.SignInLost] = 2,
        [OwnerNotificationKind.BudgetUsedUp] = 1,
        [OwnerNotificationKind.FetchFailing] = 12,
    };

    private static IEnumerable<(string Name, string Text)> Texts(string language)
    {
        var set = OwnerNotificationTemplateTexts.ByLanguage[language];
        return typeof(OwnerNotificationTemplateSet).GetProperties()
            .Select(property => (property.Name, (string)property.GetValue(set)!));
    }

    [Test]
    public void Every_language_has_every_template()
    {
        OwnerNotificationTemplateTexts.ByLanguage.Keys.ShouldBe(Languages, ignoreOrder: true);
        OwnerNotificationTemplateTexts.ByLanguage.Keys.ShouldBe(OwnerNotificationLanguages.All, ignoreOrder: true);
        foreach (var language in Languages)
        {
            Texts(language).Select(text => text.Name).Count().ShouldBe(typeof(OwnerNotificationTemplateSet).GetProperties().Length);
            Texts(language).ShouldAllBe(text => !string.IsNullOrWhiteSpace(text.Text));
        }
    }

    [Test]
    public void Templates_hold_no_placeholder_but_a_single_zero()
    {
        var withPlaceholder = new[]
        {
            nameof(OwnerNotificationTemplateSet.DeadlineSoon), nameof(OwnerNotificationTemplateSet.SignInLost),
            nameof(OwnerNotificationTemplateSet.FetchFailing), nameof(OwnerNotificationTemplateSet.OpenLink),
        };
        foreach (var language in Languages)
        {
            foreach (var (name, text) in Texts(language))
            {
                var braces = Regex.Matches(text, BraceGroup).Select(match => match.Value).ToList();
                if (withPlaceholder.Contains(name))
                {
                    braces.ShouldBe([Placeholder], $"{language} {name}");
                }
                else
                {
                    braces.ShouldBeEmpty($"{language} {name}");
                }
            }
        }
    }

    [Test]
    public void German_templates_follow_the_swiss_rules()
    {
        foreach (var (name, text) in Texts("de"))
        {
            text.ShouldNotContain(SharpS, customMessage: name);
            Regex.IsMatch(text, FormalAddress).ShouldBeFalse(name);
        }
    }

    [Test]
    public void The_plan_texts_are_exact()
    {
        OwnerNotificationTemplateTexts.ByLanguage["de"].ShouldBe(new OwnerNotificationTemplateSet(
            "Distill: Es gibt etwas zu tun.", "Notizen mit Frist heute oder morgen: {0}", "Konten, die eine neue Anmeldung brauchen: {0}",
            "Abrufe, die seit Stunden scheitern: {0}", "Das heutige KI-Budget ist aufgebraucht.", "Öffnen: {0}",
            "Details findest du in Distill.", "Distill: Testnachricht. Deine Benachrichtigungen kommen hier an."));
        OwnerNotificationTemplateTexts.ByLanguage["en"].ShouldBe(new OwnerNotificationTemplateSet(
            "Distill: something needs your attention.", "Notes with a deadline today or tomorrow: {0}",
            "Accounts that need a new sign-in: {0}", "Fetches failing for hours: {0}", "Today's AI budget is used up.", "Open: {0}",
            "Details are in Distill.", "Distill: test message. Your notifications arrive here."));
        OwnerNotificationTemplateTexts.ByLanguage["fr"].ShouldBe(new OwnerNotificationTemplateSet(
            "Distill : quelque chose demande votre attention.", "Notes avec une échéance aujourd'hui ou demain : {0}",
            "Comptes qui demandent une nouvelle connexion : {0}", "Relèves en échec depuis des heures : {0}",
            "Le budget IA du jour est épuisé.", "Ouvrir : {0}", "Les détails sont dans Distill.",
            "Distill : message de test. Vos notifications arrivent ici."));
        OwnerNotificationTemplateTexts.ByLanguage["it"].ShouldBe(new OwnerNotificationTemplateSet(
            "Distill: c'è qualcosa che richiede la tua attenzione.", "Note con scadenza oggi o domani: {0}",
            "Account che richiedono un nuovo accesso: {0}", "Recuperi che falliscono da ore: {0}", "Il budget IA di oggi è esaurito.",
            "Apri: {0}", "I dettagli sono in Distill.", "Distill: messaggio di prova. Le tue notifiche arrivano qui."));
    }

    [Test]
    public void Every_message_starts_with_Distill()
    {
        foreach (var language in Languages)
        {
            OwnerNotificationTemplates.Render(AllKinds, language, Base).Value.ShouldStartWith(Brand);
            OwnerNotificationTemplates.RenderTest(language, Base).Value.ShouldStartWith(Brand);
        }
    }

    [Test]
    public void Only_kinds_with_a_count_get_a_line_in_the_fixed_order()
    {
        var set = OwnerNotificationTemplateTexts.ByLanguage["de"];
        var counts = new Dictionary<OwnerNotificationKind, int>
        {
            [OwnerNotificationKind.DeadlineSoon] = 3,
            [OwnerNotificationKind.SignInLost] = 0,
            [OwnerNotificationKind.FetchFailing] = 12,
        };

        var lines = OwnerNotificationTemplates.Render(counts, "de", null).Value.Split('\n');

        lines.ShouldBe([set.Header, set.FetchFailing.Replace(Placeholder, "12"), set.DeadlineSoon.Replace(Placeholder, "3"), set.NoLink]);
    }

    [Test]
    public void All_four_kinds_come_in_the_order_sign_in_fetch_budget_deadline()
    {
        var set = OwnerNotificationTemplateTexts.ByLanguage["en"];

        var lines = OwnerNotificationTemplates.Render(AllKinds, "en", Base).Value.Split('\n');

        lines.ShouldBe(
        [
            set.Header, set.SignInLost.Replace(Placeholder, "2"), set.FetchFailing.Replace(Placeholder, "12"), set.BudgetUsedUp,
            set.DeadlineSoon.Replace(Placeholder, "3"), set.OpenLink.Replace(Placeholder, DashboardLink),
        ]);
    }

    [Test]
    public void The_budget_line_has_no_count()
    {
        var counts = new Dictionary<OwnerNotificationKind, int> { [OwnerNotificationKind.BudgetUsedUp] = 5 };

        var text = OwnerNotificationTemplates.Render(counts, "en", null).Value;

        text.ShouldContain(OwnerNotificationTemplateTexts.ByLanguage["en"].BudgetUsedUp);
        text.ShouldNotContain("5");
    }

    [TestCase(Base)]
    [TestCase(BaseWithSlash)]
    public void The_link_line_uses_the_validated_base_and_the_dashboard_path(string linkBase)
    {
        var text = OwnerNotificationTemplates.Render(AllKinds, "en", linkBase).Value;

        text.Split('\n').Last().ShouldBe("Open: " + DashboardLink);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("javascript:alert(1)")]
    [TestCase("https://user:secret@example.test")]
    public void Without_a_usable_base_the_no_link_line_is_used(string? linkBase)
    {
        var text = OwnerNotificationTemplates.Render(AllKinds, "en", linkBase).Value;

        text.Split('\n').Last().ShouldBe(OwnerNotificationTemplateTexts.ByLanguage["en"].NoLink);
        text.ShouldNotContain("secret");
    }

    [TestCase("xx")]
    [TestCase("")]
    [TestCase("DE")]
    public void An_unknown_language_falls_back_to_german(string language)
    {
        var fallback = OwnerNotificationTemplates.Render(AllKinds, language, Base).Value;

        fallback.ShouldBe(OwnerNotificationTemplates.Render(AllKinds, "de", Base).Value);
        OwnerNotificationTemplates.RenderTest(language, Base).Value.ShouldBe(OwnerNotificationTemplates.RenderTest("de", Base).Value);
    }

    [Test]
    public void The_test_message_is_the_test_text_with_the_link_when_a_base_is_set()
    {
        var set = OwnerNotificationTemplateTexts.ByLanguage["de"];

        OwnerNotificationTemplates.RenderTest("de", Base).Value.Split('\n')
            .ShouldBe([set.Test, set.OpenLink.Replace(Placeholder, DashboardLink)]);
        OwnerNotificationTemplates.RenderTest("de", null).Value.ShouldBe(set.Test);
    }

    [Test]
    public void The_count_is_written_without_a_culture_and_a_negative_count_gives_no_line()
    {
        var counts = new Dictionary<OwnerNotificationKind, int>
        {
            [OwnerNotificationKind.DeadlineSoon] = 1234567,
            [OwnerNotificationKind.SignInLost] = -1,
        };

        var text = OwnerNotificationTemplates.Render(counts, "en", null).Value;

        text.ShouldContain("1234567");
        text.ShouldNotContain(OwnerNotificationTemplateTexts.ByLanguage["en"].SignInLost.Replace(Placeholder, string.Empty));
    }

    [Test]
    public void The_text_type_has_no_public_constructor_and_a_string_form_without_the_value()
    {
        typeof(OwnerNotificationText).GetConstructors(BindingFlags.Public | BindingFlags.Instance).ShouldBeEmpty();
        OwnerNotificationTemplates.RenderTest("de", null).ToString().ShouldBe(nameof(OwnerNotificationText));
    }

    [Test]
    public void Only_the_templates_construct_the_text()
    {
        var files = RepositoryPaths.ApiSourceFiles().Select(path => (Name: Path.GetFileName(path), Source: File.ReadAllText(path)));

        ConstructingFiles(files).ShouldBe([TemplatesFile]);
    }

    [Test]
    public void The_scan_finds_a_second_constructing_file()
    {
        var files = new[]
        {
            (Name: TemplatesFile, Source: "return new OwnerNotificationText(value);"),
            (Name: "Sneaky.cs", Source: "var text = new OwnerNotificationText(\"x\");"),
            (Name: "Harmless.cs", Source: "var text = Templates.Render();"),
        };

        ConstructingFiles(files).ShouldBe([TemplatesFile, "Sneaky.cs"], ignoreOrder: true);
    }

    private static List<string> ConstructingFiles(IEnumerable<(string Name, string Source)> files) =>
        files.Where(file => file.Source.Contains(TextConstructor, StringComparison.Ordinal)).Select(file => file.Name).ToList();
}
