// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The routes of the setup playbook run on the real application: the session, the start per kind, the refusal of unknown kinds, the
/// add dialog's address proposal that moves the run to the provider's playbook, the texts per language, the pick of Hostpoint, a
/// Microsoft mailbox while the Microsoft sign-in is switched off (the test host knows no application id) and switched on, and the
/// explanation of a failure: the playbook's own stumble in the asked language, else the text key of the general part, else nothing.
/// </summary>
[TestFixture]
public class SetupPlaybookApiTests
{
    private const string RunPath = "/api/setup-playbook/run";
    private const string ProviderPath = "/api/setup-playbook/run/provider";
    private const string FallbackUsesPath = "/api/setup-playbook/fallback-uses";
    private const string ProposalPath = "/api/mailbox-settings/proposal";
    private const string OwnApplicationId = "an-own-application-id";

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new DistillApiFactory();
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public async Task SetUp()
    {
        _factory.Services.GetRequiredService<MicrosoftSignInOverride>().Set(null);
        (await _client.DeleteAsync(RunPath)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Without_a_session_the_run_is_401()
    {
        using var anonymous = _factory.CreateGuardedClient();

        (await anonymous.GetAsync(RunPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PostAsJsonAsync(RunPath, new { kind = "Imap" })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.DeleteAsync(RunPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PostAsJsonAsync(ProviderPath, new { key = "mail-hostpoint" })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_write_without_the_request_guard_header_is_refused()
    {
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);

        (await unguarded.PostAsJsonAsync(RunPath, new { kind = "Imap" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await unguarded.DeleteAsync(RunPath)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await _client.GetAsync(RunPath)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Without_a_run_the_answer_is_empty()
    {
        (await _client.GetAsync(RunPath)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [TestCase("Imap", "mail-generic", "address")]
    [TestCase("WhatsApp", "whatsapp", "start")]
    [TestCase("Slack", "slack", "connect")]
    public async Task A_run_starts_with_the_playbook_of_the_kind(string kind, string expectedKey, string expectedStep)
    {
        var response = await _client.PostAsJsonAsync(RunPath + "?language=de", new { kind });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var view = await response.Content.ReadFromJsonAsync<SetupPlaybookRunView>();
        view!.Kind.ShouldBe(kind);
        view.PlaybookKey.ShouldBe(expectedKey);
        view.Step!.Id.ShouldBe(expectedStep);
        view.StepNumber.ShouldBe(1);
        view.Finished.ShouldBeFalse();
        view.Prepare.ShouldNotBeEmpty();
        view.Picks.ShouldBeEmpty();
        view.Failure.ShouldBeNull();
    }

    [TestCase("imap")]
    [TestCase("0")]
    [TestCase("Fax")]
    [TestCase("")]
    public async Task An_unknown_kind_is_refused(string kind)
    {
        (await _client.PostAsJsonAsync(RunPath, new { kind })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _client.GetAsync(RunPath)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task The_proposal_of_the_add_dialog_moves_the_run_to_the_providers_playbook()
    {
        await _client.PostAsJsonAsync(RunPath, new { kind = "Imap" });

        (await _client.PostAsJsonAsync(ProposalPath, new { address = "anna@gmail.com" })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var view = await _client.GetFromJsonAsync<SetupPlaybookRunView>(RunPath + "?language=en");
        view!.PlaybookKey.ShouldBe("mail-gmail");
        view.Step!.Id.ShouldBe("sign-in");
        view.Step.Title.ShouldBe("Enter the password");
        view.NextTitle.ShouldBe("Check the connection");
        view.StepNumber.ShouldBe(2);
        view.StepCount.ShouldBe(3);
    }

    [Test]
    public async Task A_refused_proposal_leaves_the_run_where_it_is()
    {
        await _client.PostAsJsonAsync(RunPath, new { kind = "Imap" });

        (await _client.PostAsJsonAsync(ProposalPath, new { address = "not an address" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await _client.GetFromJsonAsync<SetupPlaybookRunView>(RunPath))!.Step!.Id.ShouldBe("address");
    }

    [TestCase("de", "Passwort eingeben")]
    [TestCase("fr", "Saisir le mot de passe")]
    [TestCase("it", "Inserisci la password")]
    [TestCase("xx", "Enter the password")]
    public async Task The_texts_come_in_the_asked_language_and_in_english_otherwise(string language, string expectedTitle)
    {
        await _client.PostAsJsonAsync(RunPath, new { kind = "Imap" });
        await _client.PostAsJsonAsync(ProposalPath, new { address = "anna@gmail.com" });

        (await _client.GetFromJsonAsync<SetupPlaybookRunView>(RunPath + "?language=" + language))!.Step!.Title.ShouldBe(expectedTitle);
    }

    [Test]
    public async Task Hostpoint_is_offered_while_the_generic_playbook_runs_and_can_be_picked()
    {
        await _client.PostAsJsonAsync(RunPath, new { kind = "Imap" });
        await _client.PostAsJsonAsync(ProposalPath, new { address = "anna@a-customer.example" });
        (await _client.GetFromJsonAsync<SetupPlaybookRunView>(RunPath))!.Picks.Select(pick => pick.Key).ShouldBe(["mail-hostpoint"]);

        (await _client.PostAsJsonAsync(ProviderPath, new { key = "mail-hostpoint" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var view = await _client.GetFromJsonAsync<SetupPlaybookRunView>(RunPath);
        view!.PlaybookKey.ShouldBe("mail-hostpoint");
        view.Step!.Id.ShouldBe("sign-in");
        view.Picks.ShouldBeEmpty();
    }

    [TestCase("mail-gmail")]
    [TestCase("slack")]
    [TestCase("nothing")]
    public async Task Only_a_playbook_that_is_offered_can_be_picked(string key)
    {
        await _client.PostAsJsonAsync(RunPath, new { kind = "Imap" });

        (await _client.PostAsJsonAsync(ProviderPath, new { key })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task A_provider_cannot_be_picked_before_the_address_or_once_a_provider_is_recognised()
    {
        await _client.PostAsJsonAsync(RunPath, new { kind = "Imap" });
        (await _client.GetFromJsonAsync<SetupPlaybookRunView>(RunPath))!.Picks.ShouldBeEmpty();

        (await _client.PostAsJsonAsync(ProviderPath, new { key = "mail-hostpoint" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        await _client.PostAsJsonAsync(ProposalPath, new { address = "anna@gmail.com" });
        (await _client.GetFromJsonAsync<SetupPlaybookRunView>(RunPath))!.Picks.ShouldBeEmpty();

        (await _client.PostAsJsonAsync(ProviderPath, new { key = "mail-hostpoint" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _client.GetFromJsonAsync<SetupPlaybookRunView>(RunPath))!.PlaybookKey.ShouldBe("mail-gmail");
    }

    [Test]
    public async Task Picking_without_a_run_is_a_conflict_and_ending_twice_is_harmless()
    {
        (await _client.PostAsJsonAsync(ProviderPath, new { key = "mail-hostpoint" })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await _client.DeleteAsync(RunPath)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.DeleteAsync(RunPath)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_new_start_replaces_the_run()
    {
        await _client.PostAsJsonAsync(RunPath, new { kind = "Imap" });
        await _client.PostAsJsonAsync(RunPath, new { kind = "Slack" });

        (await _client.GetFromJsonAsync<SetupPlaybookRunView>(RunPath))!.Kind.ShouldBe("Slack");
    }

    [Test]
    public async Task With_the_microsoft_sign_in_switched_off_a_hotmail_address_promises_no_code()
    {
        await _client.PostAsJsonAsync(RunPath, new { kind = "Imap" });

        await _client.PostAsJsonAsync(ProposalPath, new { address = "anna@hotmail.com" });

        var view = await _client.GetFromJsonAsync<SetupPlaybookRunView>(RunPath + "?language=de");
        view!.PlaybookKey.ShouldBe("mail-microsoft");
        view.Step!.Id.ShouldBe("switched-off");
        view.Step.Text.ShouldContain("ausgeschaltet");
        view.Step.Text.ShouldContain("Einstellungen › Konten › «Erweitert»");
        view.NextTitle.ShouldBeNull();
        view.StepNumber.ShouldBe(2);
        view.StepCount.ShouldBe(2);
    }

    [Test]
    public async Task With_the_microsoft_sign_in_switched_off_the_steps_end_at_the_step_that_says_so_from_the_first_step_on()
    {
        await _client.PostAsJsonAsync(RunPath, new { kind = "Imap" });
        await _client.PostAsJsonAsync(ProposalPath, new { address = "anna@hotmail.com" });
        var store = _factory.Services.GetRequiredService<SetupPlaybookRunStore>();
        store.Change(run => run.Reenter(SetupSignalKind.CodeShown));
        store.Read(run => run!.Step!.Id).ShouldBe("confirm");

        var behind = await _client.GetFromJsonAsync<SetupPlaybookRunView>(RunPath + "?language=de");

        behind!.Step!.Id.ShouldBe("switched-off");
        behind.StepNumber.ShouldBe(2);
        behind.StepCount.ShouldBe(2);
        behind.NextTitle.ShouldBeNull();

        store.Start(new SetupPlaybookRun(_factory.Services.GetRequiredService<SetupPlaybookCatalogue>().Get(SetupPlaybookKeys.MailMicrosoft)));
        var first = await _client.GetFromJsonAsync<SetupPlaybookRunView>(RunPath + "?language=de");

        first!.Step!.Id.ShouldBe("address");
        first.StepNumber.ShouldBe(1);
        first.StepCount.ShouldBe(2);
        first.NextTitle.ShouldBe(behind.Step.Title);
    }

    [Test]
    public async Task With_the_microsoft_sign_in_switched_on_a_hotmail_address_leads_to_the_code()
    {
        _factory.Services.GetRequiredService<MicrosoftSignInOverride>().Set(OwnApplicationId);
        await _client.PostAsJsonAsync(RunPath, new { kind = "Imap" });

        await _client.PostAsJsonAsync(ProposalPath, new { address = "anna@hotmail.com" });

        var view = await _client.GetFromJsonAsync<SetupPlaybookRunView>(RunPath + "?language=de");
        view!.PlaybookKey.ShouldBe("mail-microsoft");
        view.Step!.Id.ShouldBe("code");
        view.NextTitle.ShouldBe("Code bei Microsoft eingeben");
    }

    private void Fail(string error) =>
        _factory.Services.GetRequiredService<SetupPlaybookRunStore>().Change(run => run.Fail(error));

    [Test]
    public async Task A_stumble_of_the_playbook_explains_the_failure_in_the_asked_language()
    {
        await _client.PostAsJsonAsync(RunPath, new { kind = "Imap" });
        await _client.PostAsJsonAsync(ProposalPath, new { address = "anna@gmail.com" });
        Fail("SourceConnectionTestKind.AuthenticationFailed");

        var english = (await _client.GetFromJsonAsync<SetupPlaybookRunView>(RunPath + "?language=en"))!.Failure!;
        var german = (await _client.GetFromJsonAsync<SetupPlaybookRunView>(RunPath + "?language=de"))!.Failure!;

        english.Explain.ShouldNotBeNull();
        english.Explain.ShouldStartWith("Gmail rejected the sign-in.");
        english.Next.ShouldNotBeNullOrWhiteSpace();
        english.ExplainKey.ShouldBeNull();
        english.Count.ShouldBe(1);
        german.Explain.ShouldNotBeNull();
        german.Explain.ShouldStartWith("Gmail hat die Anmeldung abgelehnt.");
        german.Next.ShouldNotBe(english.Next);
    }

    [TestCase("Imap", "SourceConnectionTestKind.TlsFailed", "connection-test.kind.tls-failed")]
    [TestCase("Slack", "SourceConnectionTestKind.Failed", "connection-test.kind.slack-failed")]
    public async Task Without_a_stumble_the_general_part_names_the_text_key_and_a_key_of_the_kind_wins(
        string kind, string error, string expectedKey)
    {
        await _client.PostAsJsonAsync(RunPath, new { kind });
        Fail(error);

        var failure = (await _client.GetFromJsonAsync<SetupPlaybookRunView>(RunPath))!.Failure!;

        failure.Explain.ShouldBeNull();
        failure.Next.ShouldBeNull();
        failure.ExplainKey.ShouldBe(expectedKey);
    }

    [Test]
    public async Task An_error_kind_nobody_explains_has_neither_text_nor_key()
    {
        await _client.PostAsJsonAsync(RunPath, new { kind = "Slack" });
        Fail("Something.New");

        var failure = (await _client.GetFromJsonAsync<SetupPlaybookRunView>(RunPath))!.Failure!;

        failure.Explain.ShouldBeNull();
        failure.ExplainKey.ShouldBeNull();
    }

    [Test]
    public async Task The_fallback_uses_need_a_session_and_list_a_counted_use_without_any_content()
    {
        using var anonymous = _factory.CreateGuardedClient();
        var used = new DateTime(2026, 12, 8, 9, 0, 0, DateTimeKind.Utc);

        (await anonymous.GetAsync(FallbackUsesPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await _client.GetFromJsonAsync<List<SetupFallbackUseView>>(FallbackUsesPath))!.ShouldBeEmpty();

        using (var scope = _factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ISetupFallbackUseRepository>().CountAsync(
                SourceKind.Imap, "mail-gmail", "SourceConnectionTestKind.ServerUnreachable", SetupFallbackReason.Loop, used, CancellationToken.None);
        }

        var uses = await _client.GetFromJsonAsync<List<SetupFallbackUseView>>(FallbackUsesPath);

        uses!.ShouldHaveSingleItem().ShouldBe(
            new SetupFallbackUseView("Imap", "mail-gmail", "SourceConnectionTestKind.ServerUnreachable", "Loop", 1, used));
    }
}
