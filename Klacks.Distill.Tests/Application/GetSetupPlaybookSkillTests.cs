// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Enums;
using Microsoft.Extensions.Options;
using Shouldly;
using static Klacks.Distill.Tests.Application.AssistantSkillTestSupport;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The get_setup_playbook skill reads the playbook the owner is in (with the current step and the last error codes) or any playbook
/// by its key, in English, with the facts and whether they are verified. It is read-only, hidden from MCP, changes no run, and while
/// the Microsoft sign-in is switched off it names the step for that case instead of the step that would show a code.
/// </summary>
[TestFixture]
public class GetSetupPlaybookSkillTests
{
    private const string OwnApplicationId = "an-own-application-id";

    private static readonly SetupPlaybookCatalogue Catalogue = new();

    private SetupPlaybookRunStore _store = null!;
    private MicrosoftSignInOptions _microsoftSignIn = null!;
    private GetSetupPlaybookSkill _skill = null!;

    [SetUp]
    public void SetUp()
    {
        _store = new SetupPlaybookRunStore(TimeProvider.System);
        _microsoftSignIn = new MicrosoftSignInOptions { ClientId = OwnApplicationId };
        _skill = new GetSetupPlaybookSkill(new SetupPlaybookRunReader(_store, Catalogue, Options.Create(_microsoftSignIn)), Catalogue);
    }

    private async Task<AssistantSetupPlaybookResult> ReadAsync(IReadOnlyDictionary<string, object?> parameters)
    {
        var result = await _skill.ExecuteAsync(parameters, CancellationToken.None);
        result.Success.ShouldBeTrue();
        result.IsDistillAuthored.ShouldBeTrue();
        result.ContainsExternalContent.ShouldBeFalse();
        return result.Data.ShouldBeOfType<AssistantSetupPlaybookResult>();
    }

    [Test]
    public void The_skill_is_read_only_hidden_from_mcp_and_offers_every_playbook()
    {
        _skill.Name.ShouldBe(AssistantSkillNames.GetSetupPlaybook);
        _skill.IsReadOnly.ShouldBeTrue();
        _skill.McpExposure.ShouldBe(McpExposure.Hidden);
        var parameter = _skill.Parameters.ShouldHaveSingleItem();
        parameter.Name.ShouldBe(AssistantSkillParameterNames.Playbook);
        parameter.Required.ShouldBeFalse();
        parameter.EnumValues.ShouldBe(Catalogue.All.Select(playbook => playbook.Key), ignoreOrder: true);
    }

    [Test]
    public async Task Without_a_run_and_without_a_key_it_lists_the_playbooks()
    {
        var result = await ReadAsync(Call());

        result.RunActive.ShouldBeFalse();
        result.Playbook.ShouldBeNull();
        result.Steps.ShouldBeEmpty();
        result.Available.ShouldBe(Catalogue.All.Select(playbook => playbook.Key), ignoreOrder: true);
    }

    [Test]
    public async Task With_a_run_it_names_the_playbook_the_current_step_and_the_last_errors()
    {
        var run = new SetupPlaybookRun(Catalogue.Get("mail-gmail"));
        run.Signal(SetupSignalKind.ProviderRecognised);
        run.Fail("SourceConnectionTestKind.AuthenticationFailed");
        _store.Start(run);

        var result = await ReadAsync(Call());

        result.RunActive.ShouldBeTrue();
        result.Playbook.ShouldBe("mail-gmail");
        result.Kind.ShouldBe("Imap");
        result.Name.ShouldBe("Gmail");
        result.CurrentStep.ShouldBe("sign-in");
        result.LastErrors.ShouldBe(["SourceConnectionTestKind.AuthenticationFailed"]);
        result.Steps.Select(step => step.Id).ShouldBe(["address", "sign-in", "check"]);
        result.Steps[1].Title.ShouldBe("Enter the password");
        result.Prepare.ShouldNotBeEmpty();
        result.Stumbles.ShouldContain(stumble => stumble.Error == "SourceConnectionTestKind.AuthenticationFailed");
        result.Facts.ShouldNotBeEmpty();
        result.Facts.ShouldAllBe(fact => fact.Source.StartsWith("https://", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_finished_run_has_no_current_step()
    {
        var run = new SetupPlaybookRun(Catalogue.DefaultOf(SourceKind.Slack));
        run.Signal(SetupSignalKind.AccountSaved);
        _store.Start(run);

        var result = await ReadAsync(Call());

        result.RunActive.ShouldBeTrue();
        result.CurrentStep.ShouldBeNull();
    }

    [Test]
    public async Task A_key_reads_that_playbook_without_touching_the_run()
    {
        var run = new SetupPlaybookRun(Catalogue.Get("mail-gmail"));
        _store.Start(run);

        var result = await ReadAsync(Call((AssistantSkillParameterNames.Playbook, "mail-hostpoint")));

        result.Playbook.ShouldBe("mail-hostpoint");
        result.RunActive.ShouldBeFalse();
        result.CurrentStep.ShouldBeNull();
        result.LastErrors.ShouldBeEmpty();
        _store.Read(current => current!.Playbook.Key).ShouldBe("mail-gmail");
    }

    [Test]
    public async Task The_key_of_the_playbook_the_owner_is_in_reads_it_with_the_current_step()
    {
        var run = new SetupPlaybookRun(Catalogue.Get("mail-gmail"));
        run.Signal(SetupSignalKind.ProviderRecognised);
        run.Fail("SourceConnectionTestKind.AuthenticationFailed");
        _store.Start(run);

        var result = await ReadAsync(Call((AssistantSkillParameterNames.Playbook, "mail-gmail")));

        result.RunActive.ShouldBeTrue();
        result.CurrentStep.ShouldBe("sign-in");
        result.LastErrors.ShouldBe(["SourceConnectionTestKind.AuthenticationFailed"]);
    }

    [Test]
    public async Task An_unknown_key_is_refused()
    {
        var result = await _skill.ExecuteAsync(Call((AssistantSkillParameterNames.Playbook, "mail-nothing")), CancellationToken.None);

        result.Success.ShouldBeFalse();
        result.ErrorCode.ShouldBe(AssistantSkillErrors.InvalidParameter);
    }

    [Test]
    public async Task Unverified_facts_are_marked_as_unverified()
    {
        var result = await ReadAsync(Call((AssistantSkillParameterNames.Playbook, "mail-aol")));

        result.Facts.ShouldContain(fact => !fact.Verified);
    }

    [Test]
    public async Task With_the_microsoft_sign_in_switched_off_it_names_the_step_for_that_and_not_the_code()
    {
        _microsoftSignIn.ClientId = string.Empty;
        var run = new SetupPlaybookRun(Catalogue.Get(SetupPlaybookKeys.MailMicrosoft));
        run.Signal(SetupSignalKind.ProviderRecognised);
        _store.Start(run);

        var result = await ReadAsync(Call());

        result.CurrentStep.ShouldBe("switched-off");
        result.Steps.Select(step => step.Id).ShouldBe(["address", "switched-off"]);
    }

    [Test]
    public async Task A_run_that_stood_behind_the_code_when_the_microsoft_sign_in_was_switched_off_names_the_step_for_that()
    {
        var run = new SetupPlaybookRun(Catalogue.Get(SetupPlaybookKeys.MailMicrosoft));
        run.Signal(SetupSignalKind.CodeShown);
        _store.Start(run);
        _microsoftSignIn.ClientId = string.Empty;

        var result = await ReadAsync(Call());

        result.CurrentStep.ShouldBe("switched-off");
    }

    [Test]
    public async Task With_the_microsoft_sign_in_switched_off_a_playbook_read_by_key_ends_at_the_step_for_that()
    {
        _microsoftSignIn.ClientId = string.Empty;

        var result = await ReadAsync(Call((AssistantSkillParameterNames.Playbook, SetupPlaybookKeys.MailMicrosoft)));

        result.Steps.Select(step => step.Id).ShouldBe(["address", "switched-off"]);
    }

    [Test]
    public async Task With_the_microsoft_sign_in_switched_on_it_names_the_code_step()
    {
        var run = new SetupPlaybookRun(Catalogue.Get(SetupPlaybookKeys.MailMicrosoft));
        run.Signal(SetupSignalKind.ProviderRecognised);
        _store.Start(run);

        var result = await ReadAsync(Call());

        result.CurrentStep.ShouldBe("code");
        result.Steps.Select(step => step.Id).ShouldBe(["address", "code", "confirm"]);
    }

    [Test]
    public async Task The_result_names_no_account_address_host_or_secret()
    {
        _store.Start(new SetupPlaybookRun(Catalogue.Get("mail-gmail")));

        var result = await _skill.ExecuteAsync(Call(), CancellationToken.None);

        MemberNames(result).Intersect(ForbiddenMemberNames, StringComparer.OrdinalIgnoreCase).ShouldBeEmpty();
    }
}
