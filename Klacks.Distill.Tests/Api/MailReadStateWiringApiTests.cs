// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The pipeline the application builds asks the mailbox for the read state and stores it: a mail already read when the pass reads
/// it gets a read note. Only the mailbox, the distiller and the model lookup are fakes.
/// </summary>
[TestFixture]
public class MailReadStateWiringApiTests
{
    private const string AccountsPath = "/api/source-accounts";
    private const string RunPath = "/api/pipeline/run";
    private const long Uid = 10;

    private static readonly DateTime Received = new(2026, 12, 7, 8, 0, 0, DateTimeKind.Utc);

    private FakeSourceReader _reader = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _reader = new FakeSourceReader();
        _factory = new DistillApiFactory(services =>
        {
            services.AddSingleton<ISourceReader>(_reader);
            services.AddSingleton<IMessageDistiller>(new FakeDistiller());
            services.AddScoped<ILlmProviderFactory>(_ => new FakeLlmProviderFactory());
        });
        _client = await _factory.CreateSignedInClientAsync();
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task A_pass_of_the_application_asks_for_the_read_state_and_writes_it_into_the_note()
    {
        var body = new { displayName = "Mail", host = "imap.read-state-wiring.example", port = 993, useSsl = true, userName = "me", password = "secret" };
        var created = await _client.PostAsJsonAsync(AccountsPath, body);
        created.StatusCode.ShouldBe(HttpStatusCode.OK);
        var accountId = Guid.Parse((await created.Content.ReadAsStringAsync()).Trim('"'));
        _reader.MessagesByAccount[accountId] =
        [
            new SourceMessage(Uid, $"{FakeSourceReader.UidValidity}:{Uid}", "Anna", "anna@example.org", "Subject", Received, "Body", false, MessagePlatform.Mail),
        ];
        _reader.ReadStates[Uid] = SourceReadState.Read;

        (await _client.PostAsync(RunPath, null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        _reader.ReceivedReadStateRequests.ShouldHaveSingleItem().ShouldNotBeNull();
        await using var context = TestDatabase.CreateContext();
        var note = await context.MessageNotes.AsNoTracking().SingleAsync();
        note.SourceReadState.ShouldBe(SourceReadState.Read);
    }
}
