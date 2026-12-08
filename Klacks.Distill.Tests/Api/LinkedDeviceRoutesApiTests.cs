// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Klacks.Distill.Tests.LinkedDevices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The account routes for a WhatsApp account through the real application: password and AI mode answer 409, the preview switch 204,
/// the connection test answers HelperMissing without a configured helper, delete answers 204 with <c>failed</c> when nothing could be
/// unlinked, and the helpers and sessions lists answer their shapes.
/// </summary>
[TestFixture]
public class LinkedDeviceRoutesApiTests
{
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;
    private Guid _account;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _factory = new DistillApiFactory();
        _client = await _factory.CreateSignedInClientAsync();
        _account = Guid.NewGuid();
        await using var context = TestDatabase.CreateContext();
        await new SourceAccountRepository(context).AddLinkedDeviceAsync(new SourceAccount
        {
            Id = _account, Kind = SourceKind.WhatsApp, AuthKind = SourceAuthKind.LinkedDevice, DisplayName = "WhatsApp", UserName = "Owner (…42)",
            ProtectedSecret = "unreadable", IsEnabled = true, ProcessingMode = SourceProcessingMode.NotifyOnly,
            ExternalUserId = LinkedDeviceTestData.SelfKey, CreatedUtc = DateTime.UtcNow,
        }, CancellationToken.None);
    }

    [TearDown]
    public async Task TearDown()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        await TestDatabase.RemoveOwnerAsync();
    }

    [Test]
    public async Task The_password_and_the_ai_mode_answer_409_and_the_preview_switch_204()
    {
        (await _client.PutAsJsonAsync($"/api/source-accounts/{_account}/password", new { password = "x" })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await _client.PutAsJsonAsync($"/api/source-accounts/{_account}/processing-mode", new { mode = "Distill" })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await _client.PutAsJsonAsync($"/api/source-accounts/{_account}/processing-mode", new { mode = "NotifyOnly", notifyPreviewEnabled = false }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await using var check = TestDatabase.CreateContext();
        var stored = await check.SourceAccounts.AsNoTracking().SingleAsync();
        (stored.ProcessingMode, stored.NotifyPreviewEnabled).ShouldBe((SourceProcessingMode.NotifyOnly, false));
    }

    [Test]
    public async Task The_connection_test_answers_helper_missing_without_a_configured_helper()
    {
        var answer = await _client.PostAsync($"/api/source-accounts/{_account}/test", null);

        answer.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = JsonDocument.Parse(await answer.Content.ReadAsStringAsync()).RootElement;
        (body.GetProperty("ok").GetBoolean(), body.GetProperty("kind").GetString()).ShouldBe((false, "HelperMissing"));
        body.GetProperty("messageCount").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task Delete_answers_204_with_failed_when_nothing_could_be_unlinked_and_removes_the_account()
    {
        var answer = await _client.DeleteAsync($"/api/source-accounts/{_account}");

        answer.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        answer.Headers.GetValues(RemoteLogoutHeaders.HeaderName).Single().ShouldBe(RemoteLogoutHeaders.Failed);
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(0);
        (await _client.DeleteAsync($"/api/source-accounts/{_account}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task The_signal_helper_install_reports_a_download_that_failed_and_installs_nothing()
    {
        var answer = await _client.PostAsync("/api/linked-device-helpers/signal/install", null);

        answer.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await answer.Content.ReadAsStringAsync()).ShouldBe(SignalHelperAssets.ForCurrentMachine() is null
            ? "{\"outcome\":\"Unsupported\"}"
            : "{\"outcome\":\"DownloadFailed\"}");
        var binaries = Path.Combine(_factory.HelperDataPath, "bin");
        (Directory.Exists(binaries) ? Directory.GetFileSystemEntries(binaries) : []).ShouldBeEmpty();
    }

    [Test]
    public async Task The_helpers_list_names_both_networks_as_not_installed_and_the_sessions_list_is_empty()
    {
        var helpers = JsonDocument.Parse(await _client.GetStringAsync("/api/linked-device-helpers")).RootElement.EnumerateArray().ToList();
        helpers.Select(helper => helper.GetProperty("network").GetString()).ShouldBe(["WhatsApp", "Signal"]);
        helpers.ShouldAllBe(helper => !helper.GetProperty("available").GetBoolean());
        helpers[0].GetProperty("reason").GetString().ShouldBe("NotConfigured");
        helpers[0].GetProperty("installable").GetBoolean().ShouldBeFalse();
        var buildHere = SignalHelperAssets.ForCurrentMachine() is not null;
        helpers[1].GetProperty("reason").GetString().ShouldBe(buildHere ? "FileMissing" : "NotConfigured");
        helpers[1].GetProperty("installable").GetBoolean().ShouldBe(buildHere);
        helpers.ShouldAllBe(helper => !helper.GetProperty("updateAvailable").GetBoolean());
        helpers.ShouldAllBe(helper => helper.GetProperty("ageWarning").ValueKind == JsonValueKind.False
            && helper.GetProperty("helperVersion").ValueKind == JsonValueKind.Null && helper.GetProperty("ageDays").ValueKind == JsonValueKind.Null
            && helper.GetProperty("builtUtc").ValueKind == JsonValueKind.Null);

        (await _client.GetStringAsync("/api/linked-device-sessions")).ShouldBe("[]");
        (await _client.PostAsync($"/api/linked-device-sessions/{Guid.NewGuid()}/restart", null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_restart_of_a_helper_that_was_not_stopped_answers_409_not_stopped()
    {
        await _client.PostAsync($"/api/source-accounts/{_account}/test", null);
        await _factory.Services.GetRequiredService<HelperSupervisor>().TickAsync(CancellationToken.None);

        var answer = await _client.PostAsync($"/api/linked-device-sessions/{_account}/restart", null);

        answer.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        JsonDocument.Parse(await answer.Content.ReadAsStringAsync()).RootElement.GetProperty("kind").GetString().ShouldBe("NotStopped");
        var sessions = JsonDocument.Parse(await _client.GetStringAsync("/api/linked-device-sessions")).RootElement.EnumerateArray().ToList();
        sessions.Single().GetProperty("accountId").GetGuid().ShouldBe(_account);
    }
}
