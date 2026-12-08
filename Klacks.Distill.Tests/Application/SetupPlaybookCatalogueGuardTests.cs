// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The setup playbooks as shipped data: one default playbook per source kind, every text in four languages, unique keys that are the
/// file names, steps a run can follow (no signal finishes two of them; the last one ends on what the add dialog of the kind really reports: a chat
/// account is saved without a connection test), and facts that name their source and the day they were checked. For mail there is one playbook
/// per provider of the specification and per provider the proposal service knows; only HostPoint is offered as a pick.
/// </summary>
[TestFixture]
public partial class SetupPlaybookCatalogueGuardTests
{
    private const string IsoDate = "yyyy-MM-dd";
    private const string FirstMailStep = "address";

    private static readonly SetupPlaybookCatalogue Catalogue = new();

    private static readonly string[] SpecProviders =
    [
        "mail-microsoft", "mail-gmail", "mail-yahoo", "mail-icloud", "mail-gmx", "mail-webde", "mail-bluewin",
        "mail-telekom", "mail-posteo", "mail-mailboxorg", "mail-aol", "mail-hostpoint",
    ];

    private static IEnumerable<SourceKind> Kinds() => Enum.GetValues<SourceKind>();

    private static IEnumerable<TestCaseData> Playbooks() =>
        Catalogue.All.Select(playbook => new TestCaseData(playbook).SetArgDisplayNames(playbook.Key));

    private static IEnumerable<(string Where, SetupPlaybookText Text)> TextsOf(SetupPlaybook playbook)
    {
        yield return ("name", playbook.Name);
        foreach (var (line, index) in playbook.Prepare.Select((line, index) => (line, index)))
        {
            yield return ($"prepare[{index}]", line);
        }

        foreach (var step in playbook.Steps)
        {
            yield return ($"step {step.Id} title", step.Title);
            yield return ($"step {step.Id} text", step.Text);
            yield return ($"step {step.Id} why", step.Why);
        }

        foreach (var stumble in playbook.Stumbles)
        {
            yield return ($"stumble {stumble.Error} explain", stumble.Explain);
            yield return ($"stumble {stumble.Error} next", stumble.Next);
        }

        if (playbook.SignInOffStep is { } off)
        {
            yield return ($"step {off.Id} title", off.Title);
            yield return ($"step {off.Id} text", off.Text);
            yield return ($"step {off.Id} why", off.Why);
        }
    }

    [TestCaseSource(nameof(Kinds))]
    public void Every_source_kind_has_exactly_one_default_playbook(SourceKind kind)
    {
        Catalogue.All.Count(playbook => playbook.Kind == kind && playbook.Provider is null).ShouldBe(1);
        Catalogue.DefaultOf(kind).Kind.ShouldBe(kind);
    }

    [Test]
    public void The_default_mail_playbook_is_the_generic_one()
    {
        Catalogue.DefaultOf(SourceKind.Imap).Key.ShouldBe(SetupPlaybookKeys.MailGeneric);
    }

    [Test]
    public void The_keys_are_unique_lower_case_and_the_file_name()
    {
        var keys = Catalogue.All.Select(playbook => playbook.Key).ToList();

        keys.Distinct(StringComparer.Ordinal).Count().ShouldBe(keys.Count);
        keys.ShouldAllBe(key => KeyRule().IsMatch(key));
        keys.ShouldBe(Catalogue.ResourceKeys, ignoreOrder: true);
    }

    [TestCaseSource(nameof(Playbooks))]
    public void Every_text_is_there_in_four_languages(SetupPlaybook playbook)
    {
        foreach (var (where, text) in TextsOf(playbook))
        {
            foreach (var language in SetupPlaybookLanguages.All)
            {
                text.In(language).ShouldNotBeNullOrWhiteSpace($"{playbook.Key}: {where} in {language}");
            }
        }
    }

    [TestCaseSource(nameof(Playbooks))]
    public void No_text_holds_a_placeholder_or_a_sharp_s_in_german(SetupPlaybook playbook)
    {
        foreach (var (where, text) in TextsOf(playbook))
        {
            foreach (var language in SetupPlaybookLanguages.All)
            {
                Placeholder().IsMatch(text.In(language)).ShouldBeFalse($"{playbook.Key}: {where} in {language}");
            }

            text.De.ShouldNotContain("ß", Case.Sensitive, $"{playbook.Key}: {where}");
        }
    }

    [TestCaseSource(nameof(Playbooks))]
    public void Every_playbook_has_steps_with_unique_ids(SetupPlaybook playbook)
    {
        playbook.Steps.ShouldNotBeEmpty();
        playbook.Steps.Select(step => step.Id).Distinct(StringComparer.Ordinal).Count().ShouldBe(playbook.Steps.Count);
        playbook.Steps.ShouldAllBe(step => KeyRule().IsMatch(step.Id));
        playbook.Stumbles.Select(stumble => stumble.Error).Distinct(StringComparer.Ordinal).Count().ShouldBe(playbook.Stumbles.Count);
        playbook.Stumbles.ShouldAllBe(stumble => ErrorRule().IsMatch(stumble.Error));
    }

    [TestCaseSource(nameof(Playbooks))]
    public void A_mail_playbook_starts_with_the_address(SetupPlaybook playbook)
    {
        if (playbook.Kind != SourceKind.Imap)
        {
            return;
        }

        playbook.Steps.Count.ShouldBeGreaterThan(1);
        playbook.Steps[0].Id.ShouldBe(FirstMailStep);
        playbook.Steps[0].DoneOn.ShouldBe(SetupSignalKind.ProviderRecognised);
    }

    [TestCaseSource(nameof(Playbooks))]
    public void No_signal_finishes_two_steps_of_a_playbook(SetupPlaybook playbook)
    {
        playbook.Steps.ShouldAllBe(step => Enum.IsDefined(step.DoneOn));
        playbook.Steps.Select(step => step.DoneOn).Distinct().Count().ShouldBe(playbook.Steps.Count);
    }

    [TestCaseSource(nameof(Playbooks))]
    public void The_last_step_ends_on_what_the_add_dialog_of_the_kind_reports(SetupPlaybook playbook)
    {
        var expected = playbook.Kind switch
        {
            SourceKind.Imap when playbook.Key == SetupPlaybookKeys.MailMicrosoft => SetupSignalKind.SignInCompleted,
            SourceKind.Imap or SourceKind.WhatsApp or SourceKind.Signal => SetupSignalKind.ConnectionVerified,
            _ => SetupSignalKind.AccountSaved,
        };

        playbook.Steps[^1].DoneOn.ShouldBe(expected);
    }

    [TestCaseSource(nameof(Playbooks))]
    public void Only_the_microsoft_playbook_has_a_step_for_the_switched_off_sign_in_and_it_stands_in_for_the_code_step(SetupPlaybook playbook)
    {
        if (playbook.Key != SetupPlaybookKeys.MailMicrosoft)
        {
            playbook.SignInOffStep.ShouldBeNull();
            return;
        }

        var off = playbook.SignInOffStep.ShouldNotBeNull();
        KeyRule().IsMatch(off.Id).ShouldBeTrue();
        playbook.Steps.Select(step => step.Id).ShouldNotContain(off.Id);
        off.DoneOn.ShouldBe(SetupSignalKind.CodeShown);
        var replaced = playbook.Steps.Single(step => step.DoneOn == off.DoneOn);
        playbook.StepShown(replaced, microsoftSignInOn: false).ShouldBeSameAs(off);
        playbook.StepShown(replaced, microsoftSignInOn: true).ShouldBeSameAs(replaced);
        playbook.Steps.Where(step => step != replaced)
            .ShouldAllBe(step => ReferenceEquals(playbook.StepShown(step, false), step));
    }

    [TestCaseSource(nameof(Playbooks))]
    public void Provider_names_and_domains_are_written_out_and_domains_are_lower_case(SetupPlaybook playbook)
    {
        playbook.ProviderNames.ShouldAllBe(name => !string.IsNullOrWhiteSpace(name));
        playbook.Domains.ShouldAllBe(domain => !string.IsNullOrWhiteSpace(domain) && domain == domain.ToLowerInvariant());
    }

    [TestCaseSource(nameof(Playbooks))]
    public void Every_fact_names_its_source_and_the_day_it_was_checked(SetupPlaybook playbook)
    {
        foreach (var fact in playbook.Facts)
        {
            fact.Claim.ShouldNotBeNullOrWhiteSpace(playbook.Key);
            Uri.TryCreate(fact.Source, UriKind.Absolute, out var source).ShouldBeTrue($"{playbook.Key}: {fact.Claim}");
            source!.Scheme.ShouldBe(Uri.UriSchemeHttps);
            DateOnly.TryParseExact(fact.Checked, IsoDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
                .ShouldBeTrue($"{playbook.Key}: {fact.Claim}");
        }
    }

    [Test]
    public void Only_mail_playbooks_can_be_picked_or_matched_by_name_or_domain()
    {
        foreach (var playbook in Catalogue.All.Where(playbook => playbook.Kind != SourceKind.Imap))
        {
            playbook.Pickable.ShouldBeFalse(playbook.Key);
            playbook.ProviderNames.ShouldBeEmpty(playbook.Key);
            playbook.Domains.ShouldBeEmpty(playbook.Key);
        }
    }

    [TestCaseSource(nameof(SpecProviders))]
    public void Every_provider_of_the_spec_has_a_mail_playbook(string key)
    {
        var playbook = Catalogue.Find(key);

        playbook.ShouldNotBeNull();
        playbook.Kind.ShouldBe(SourceKind.Imap);
        playbook.Provider.ShouldNotBeNullOrWhiteSpace();
    }

    [Test]
    public void Every_provider_the_proposal_service_knows_has_a_playbook()
    {
        var named = Catalogue.All.SelectMany(playbook => playbook.ProviderNames).ToHashSet(StringComparer.Ordinal);

        foreach (var provider in KnownMailProviders.All)
        {
            named.ShouldContain(provider.Name);
        }
    }

    [Test]
    public void No_provider_name_and_no_domain_belongs_to_two_playbooks()
    {
        var names = Catalogue.All.SelectMany(playbook => playbook.ProviderNames).ToList();
        var domains = Catalogue.All.SelectMany(playbook => playbook.Domains).ToList();

        names.Distinct(StringComparer.Ordinal).Count().ShouldBe(names.Count);
        domains.Distinct(StringComparer.OrdinalIgnoreCase).Count().ShouldBe(domains.Count);
    }

    [TestCaseSource(nameof(SpecProviders))]
    public void A_provider_playbook_with_a_password_carries_at_least_one_fact(string key)
    {
        if (key == SetupPlaybookKeys.MailMicrosoft)
        {
            return;
        }

        Catalogue.Get(key).Facts.ShouldNotBeEmpty();
    }

    [TestCaseSource(nameof(SpecProviders))]
    public void Every_provider_playbook_can_be_reached_by_name_by_domain_or_as_a_pick(string key)
    {
        var playbook = Catalogue.Get(key);

        (key == SetupPlaybookKeys.MailMicrosoft || playbook.ProviderNames.Count > 0 || playbook.Domains.Count > 0 || playbook.Pickable)
            .ShouldBeTrue();
    }

    [Test]
    public void Only_hostpoint_is_offered_as_a_pick()
    {
        Catalogue.PickableOf(SourceKind.Imap).Select(playbook => playbook.Key).ShouldBe([SetupPlaybookKeys.MailHostPoint]);
    }

    [GeneratedRegex(@"\A[a-z][a-z0-9-]{1,40}\z")]
    private static partial Regex KeyRule();

    [GeneratedRegex(@"\A[A-Za-z]+\.[A-Za-z]+\z")]
    private static partial Regex ErrorRule();

    [GeneratedRegex(@"\{\{|\}\}|TODO|TBD|\?\?\?")]
    private static partial Regex Placeholder();
}
