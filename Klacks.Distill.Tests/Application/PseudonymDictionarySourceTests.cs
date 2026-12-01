// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The masking dictionary of the assistant is built from the dictionary source of the repository: sender names as names, sender
/// addresses, account user names and hosts as handles and hosts, and the names of the verified known services stay readable (owner
/// decision Q10).
/// </summary>
[TestFixture]
public class PseudonymDictionarySourceTests
{
    [Test]
    public async Task Names_handles_hosts_and_user_names_are_masked_and_known_services_stay_readable()
    {
        var source = Substitute.For<IAssistantDictionarySource>();
        source.ListDictionaryValuesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new AssistantDictionaryValues(
            ["Anna Meier", KnownServices.All[0].DisplayName],
            ["anna@example.ch", "@anna_m"],
            ["owner@mail.example", "worker"],
            ["imap.mail-host.example"],
            []));

        var dictionary = await new PseudonymDictionarySource(source).BuildAsync(CancellationToken.None);

        var map = new PseudonymMap();
        var masked = PseudonymTextPseudonymizer.Pseudonymize(
            "Anna Meier, GitHub, github, @anna_m, anna@example.ch, imap.mail-host.example, worker, owner@mail.example", dictionary, map);
        masked.ShouldBe("NAME-0001, GitHub, github, NAME-0002, MAIL-0001, NAME-0003, NAME-0004, MAIL-0002");
        await source.Received(1).ListDictionaryValuesAsync(AssistantDefaults.MaxDictionaryNames, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Every_known_service_name_and_key_is_readable()
    {
        var source = Substitute.For<IAssistantDictionarySource>();
        source.ListDictionaryValuesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new AssistantDictionaryValues(
            KnownServices.All.SelectMany(service => new[] { service.DisplayName, service.Key }).ToList(), [], [], [], []));

        var dictionary = await new PseudonymDictionarySource(source).BuildAsync(CancellationToken.None);

        dictionary.PhraseCount.ShouldBe(0);
    }

    [Test]
    public async Task Account_display_names_are_masked_as_names_and_a_display_name_that_is_an_address_as_a_handle()
    {
        var source = Substitute.For<IAssistantDictionarySource>();
        source.ListDictionaryValuesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new AssistantDictionaryValues(
            [], [], [], [], ["Heribert Privat", "Work", "owner@mail.example"]));

        var dictionary = await new PseudonymDictionarySource(source).BuildAsync(CancellationToken.None);

        var masked = PseudonymTextPseudonymizer.Pseudonymize(
            "What came in on Heribert Privat and on heribert privat, on Work, work and owner@mail.example?", dictionary, new PseudonymMap());
        masked.ShouldNotContain("Privat");
        masked.ShouldNotContain("Heribert");
        masked.ShouldNotContain("owner@");
        masked.ShouldContain("NAME-0001");
        masked.ShouldContain("on NAME-0002,");
        masked.ShouldContain(" work ");
    }

    [Test]
    public async Task A_failing_source_fails_the_build()
    {
        var source = Substitute.For<IAssistantDictionarySource>();
        source.ListDictionaryValuesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns<Task<AssistantDictionaryValues>>(
            _ => throw new InvalidOperationException("source failed"));

        await Should.ThrowAsync<InvalidOperationException>(() => new PseudonymDictionarySource(source).BuildAsync(CancellationToken.None));
    }
}
