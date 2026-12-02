// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models.Assistant;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Application;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The action routes on the real application (the audit in memory): the guard header, the cross-site refusal and the session come
/// first; a confirm of a card that is not open is 404 with a code; a card runs once however often it is confirmed; cancel drops it;
/// an undo after a later change is 409 ChangedMeanwhile; the audit lists what ran; no answer carries more than a code.
/// </summary>
[TestFixture]
public class AssistantActionsControllerTests
{
    private const string ActionsPath = "/api/assistant/actions";

    private readonly FakeAssistantActionLog _audit = new();
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp() =>
        _factory = new DistillApiFactory(services =>
        {
            services.RemoveAll<IAssistantActionLogRepository>();
            services.AddSingleton<IAssistantActionLogRepository>(_audit);
        });

    [OneTimeTearDown]
    public void OneTimeTearDown() => _factory.Dispose();

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _audit.Entries.Clear();
        Store.Cancel();
        _client = await _factory.CreateSignedInClientAsync();
    }

    [TearDown]
    public void TearDown() => _client.Dispose();

    private IPendingAssistantActionStore Store => _factory.Services.GetRequiredService<IPendingAssistantActionStore>();

    [Test]
    public async Task Without_the_request_header_confirm_is_403()
    {
        var pending = Open("5000");
        using var client = await _factory.CreateSignedInClientAsync(guarded: false);

        (await client.PostAsync(Confirm(pending), null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        Store.Current().ShouldNotBeNull();
    }

    [Test]
    public async Task Without_a_session_it_is_refused()
    {
        var pending = Open("5000");
        using var anonymous = _factory.CreateGuardedClient(allowAutoRedirect: false);

        (await anonymous.PostAsync(Confirm(pending), null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.GetAsync(ActionsPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        Store.Current().ShouldNotBeNull();
    }

    [Test]
    public async Task A_cross_site_request_is_refused()
    {
        var pending = Open("5000");
        using var request = new HttpRequestMessage(HttpMethod.Post, Confirm(pending));
        request.Headers.Add(RequestGuardHeaders.FetchSiteHeaderName, RequestGuardHeaders.CrossSiteValue);

        (await _client.SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        Store.Current().ShouldNotBeNull();
    }

    [Test]
    public async Task Confirm_of_an_unknown_id_is_404_with_a_code_only()
    {
        Open("5000");

        var response = await _client.PostAsync(Confirm(Guid.NewGuid()), null);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).ShouldBe("{\"code\":\"ActionNotOpen\"}");
        _audit.Entries.ShouldBeEmpty();
    }

    [Test]
    public async Task Confirm_twice_executes_once()
    {
        var pending = Open("5000");

        var first = await _client.PostAsync(Confirm(pending), null);
        var second = await _client.PostAsync(Confirm(pending), null);

        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var answer = JsonDocument.Parse(await first.Content.ReadAsStringAsync());
        answer.RootElement.GetProperty("outcome").GetString().ShouldBe(nameof(AssistantActionOutcome.Executed));
        answer.RootElement.GetProperty("value").GetString().ShouldBe("5000");
        answer.RootElement.GetProperty("canUndo").GetBoolean().ShouldBeTrue();
        second.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        _audit.Entries.ShouldHaveSingleItem().Origin.ShouldBe(AssistantActionOrigin.ConfirmIcon);
    }

    [Test]
    public async Task Cancel_drops_the_card_and_a_later_confirm_is_404()
    {
        var pending = Open("5000");

        (await _client.DeleteAsync($"{ActionsPath}/{pending}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.PostAsync(Confirm(pending), null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        _audit.Entries.ShouldBeEmpty();
    }

    [Test]
    public async Task Undo_restores_and_then_returns_not_undoable_and_changed_meanwhile_as_409_with_codes()
    {
        await _client.PostAsync(Confirm(Open("5000")), null);
        var first = _audit.Entries.Single().Id;

        (await _client.PostAsync(Undo(first), null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var again = await _client.PostAsync(Undo(first), null);
        again.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await again.Content.ReadAsStringAsync()).ShouldBe("{\"code\":\"NotUndoable\"}");

        await _client.PostAsync(Confirm(Open("7000")), null);
        var second = _audit.Entries.Last().Id;
        await _client.PostAsync(Confirm(Open("9000")), null);
        var changed = await _client.PostAsync(Undo(second), null);
        changed.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await changed.Content.ReadAsStringAsync()).ShouldBe("{\"code\":\"ChangedMeanwhile\"}");
    }

    [Test]
    public async Task Undo_of_an_unknown_entry_is_404_with_a_code()
    {
        var response = await _client.PostAsync(Undo(Guid.NewGuid()), null);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).ShouldBe("{\"code\":\"ActionNotFound\"}");
    }

    [Test]
    public async Task The_audit_lists_what_ran_newest_first()
    {
        await _client.PostAsync(Confirm(Open("5000")), null);

        using var list = JsonDocument.Parse(await _client.GetStringAsync(ActionsPath));

        var entry = list.RootElement.EnumerateArray().ShouldHaveSingleItem();
        entry.GetProperty("kind").GetString().ShouldBe(nameof(AssistantActionKind.DailyTokenLimit));
        entry.GetProperty("afterValue").GetString().ShouldBe("5000");
        entry.GetProperty("canUndo").GetBoolean().ShouldBeTrue();
    }

    private Guid Open(string budget)
    {
        var action = new PendingAssistantAction(
            Guid.NewGuid(), AssistantActionKind.DailyTokenLimit, [], budget, null, DateTime.UtcNow.AddMinutes(5));
        Store.Open(action);
        return action.Id;
    }

    private static string Confirm(Guid pendingId) => $"{ActionsPath}/{pendingId}/confirm";

    private static string Undo(Guid logId) => $"{ActionsPath}/log/{logId}/undo";
}
