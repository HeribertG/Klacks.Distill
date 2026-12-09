// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The channel guide and the run of a setup playbook together, through the real routes: while the run of the kind awaits the check of
/// a mailbox saved in it, the kind stays open in the guide's overview although the account exists; the green test of that mailbox
/// releases it. Without a run, after the run was ended, and with a run that was started after the mailbox existed, an account alone
/// finishes the kind as before. A new start of the same kind (a reloaded page) keeps the run that awaits the check.
/// </summary>
[TestFixture]
public class ChannelSetupPlaybookGateApiTests
{
    private const string OverviewPath = "/api/channel-setup";
    private const string ChoosePath = "/api/channel-setup/choose";
    private const string RunPath = "/api/setup-playbook/run";
    private const string ProposalPath = "/api/mailbox-settings/proposal";
    private const string AccountsPath = "/api/source-accounts";
    private const string Mail = "Imap";

    private FakeSourceConnectionTester _tester = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _tester = new FakeSourceConnectionTester { Result = SourceConnectionTestResult.Failure(SourceConnectionTestKind.AuthenticationFailed) };
        _factory = new DistillApiFactory(services => services.AddSingleton<ISourceConnectionTester>(_tester));
        _client = await _factory.CreateSignedInClientAsync();
        (await _client.PostAsJsonAsync(ChoosePath, new { kinds = new[] { Mail } })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task The_guide_stays_at_mail_until_the_mailbox_saved_in_the_run_tests_green()
    {
        await _client.PostAsJsonAsync(RunPath, new { kind = Mail });
        await _client.PostAsJsonAsync(ProposalPath, new { address = "anna@gmail.com" });
        var mailbox = await CreateMailboxAsync();

        (await OpenAsync()).ShouldBe([Mail]);
        (await MailDoneAsync()).ShouldBeFalse();

        await _client.PostAsync($"{AccountsPath}/{mailbox}/test", null);

        (await OpenAsync()).ShouldBe([Mail]);
        var failed = await _client.GetFromJsonAsync<SetupPlaybookRunView>(RunPath);
        failed!.Step!.Id.ShouldBe("check");
        failed.Failure!.Error.ShouldBe("SourceConnectionTestKind.AuthenticationFailed");

        _tester.Result = SourceConnectionTestResult.ConnectedWithoutCount();
        await _client.PostAsync($"{AccountsPath}/{mailbox}/test", null);

        (await OpenAsync()).ShouldBeEmpty();
        (await MailDoneAsync()).ShouldBeTrue();
        (await _client.GetFromJsonAsync<SetupPlaybookRunView>(RunPath))!.Finished.ShouldBeTrue();
    }

    [Test]
    public async Task A_dialog_opened_after_the_run_finished_does_not_hold_mail_again()
    {
        _tester.Result = SourceConnectionTestResult.ConnectedWithoutCount();
        await _client.PostAsJsonAsync(RunPath, new { kind = Mail });
        await _client.PostAsJsonAsync(ProposalPath, new { address = "anna@gmail.com" });
        var mailbox = await CreateMailboxAsync();
        await _client.PostAsync($"{AccountsPath}/{mailbox}/test", null);
        (await OpenAsync()).ShouldBeEmpty();

        await _client.PostAsJsonAsync(ProposalPath, new { address = "anna@gmail.com" });

        (await OpenAsync()).ShouldBeEmpty();
        (await _client.GetFromJsonAsync<SetupPlaybookRunView>(RunPath))!.Finished.ShouldBeTrue();
    }

    [Test]
    public async Task Removing_the_mailbox_the_run_awaits_lets_an_older_account_of_this_guide_count_again()
    {
        await CreateMailboxAsync();
        await _client.PostAsJsonAsync(RunPath, new { kind = Mail });
        var failed = await CreateMailboxAsync("second");
        (await OpenAsync()).ShouldBe([Mail]);

        (await _client.DeleteAsync($"{AccountsPath}/{failed}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await OpenAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task Without_a_run_a_saved_mailbox_finishes_the_kind_as_before()
    {
        await CreateMailboxAsync();

        (await OpenAsync()).ShouldBeEmpty();
        (await MailDoneAsync()).ShouldBeTrue();
    }

    [Test]
    public async Task Ending_the_run_releases_the_kind()
    {
        await _client.PostAsJsonAsync(RunPath, new { kind = Mail });
        await CreateMailboxAsync();
        (await OpenAsync()).ShouldBe([Mail]);

        await _client.DeleteAsync(RunPath);

        (await OpenAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_run_started_after_the_mailbox_existed_does_not_hold_the_kind()
    {
        await CreateMailboxAsync();

        await _client.PostAsJsonAsync(RunPath, new { kind = Mail });

        (await OpenAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_new_start_of_the_same_kind_keeps_the_run_that_awaits_the_check()
    {
        await _client.PostAsJsonAsync(RunPath, new { kind = Mail });
        await _client.PostAsJsonAsync(ProposalPath, new { address = "anna@gmail.com" });
        await CreateMailboxAsync();

        var again = await (await _client.PostAsJsonAsync(RunPath, new { kind = Mail })).Content.ReadFromJsonAsync<SetupPlaybookRunView>();

        again!.Step!.Id.ShouldBe("check");
        again.PlaybookKey.ShouldBe("mail-gmail");
        (await OpenAsync()).ShouldBe([Mail]);
    }

    [Test]
    public async Task The_run_of_another_kind_replaces_the_one_that_awaits_the_check_and_releases_mail()
    {
        await _client.PostAsJsonAsync(RunPath, new { kind = Mail });
        await CreateMailboxAsync();

        await _client.PostAsJsonAsync(RunPath, new { kind = "Slack" });

        (await OpenAsync()).ShouldBeEmpty();
    }

    private async Task<Guid> CreateMailboxAsync(string userName = "me")
    {
        var created = await _client.PostAsJsonAsync(AccountsPath, new
        {
            displayName = "Private", host = "imap.example.org", port = 993, useSsl = true, userName, password = "a-mailbox-password",
        });
        created.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await created.Content.ReadFromJsonAsync<Guid>();
    }

    private async Task<JsonElement> OverviewAsync() =>
        JsonDocument.Parse(await _client.GetStringAsync(OverviewPath)).RootElement.Clone();

    private async Task<List<string?>> OpenAsync() =>
        [.. (await OverviewAsync()).GetProperty("open").EnumerateArray().Select(kind => kind.GetString())];

    private async Task<bool> MailDoneAsync() =>
        (await OverviewAsync()).GetProperty("channels").EnumerateArray()
            .Single(entry => entry.GetProperty("kind").GetString() == Mail).GetProperty("done").GetBoolean();
}
