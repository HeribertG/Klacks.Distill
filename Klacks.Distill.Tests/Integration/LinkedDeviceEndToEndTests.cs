// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.LinkedDevices;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The stage's acceptance test (design 11, C3): a fake WhatsApp account produces notes end to end: the supervisor starts the helper,
/// the first drain delivers three messages, each becomes one reference and one note made without AI, each is acknowledged exactly
/// once, the account's sync time is written, and nothing else (no cursor, no backlog value, no model call, no token count).
/// </summary>
[TestFixture]
public class LinkedDeviceEndToEndTests
{
    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task A_fake_whatsapp_account_produces_notes_end_to_end()
    {
        await using var harness = new SupervisorHarness();
        var (account, _, _) = await harness.SeedAsync();
        harness.Fakes.Create = _ =>
        {
            var helper = new FakeHelper();
            var respond = helper.Respond;
            var acks = 0;
            helper.Respond = line => FakeHelper.TypeOf(line) switch
            {
                "connect" => [HelperSessionTests.Line(1, "E1")],
                "ack" => ++acks switch
                {
                    1 => [HelperSessionTests.Line(2, "E2")],
                    2 => [HelperSessionTests.Line(3, "E3")],
                    _ => ["{\"t\":\"drained\",\"count\":3,\"completed\":true}"],
                },
                _ => respond(line),
            };
            return helper;
        };

        await harness.TickAsync();

        var fake = harness.Fakes.Last;
        fake.Received.Where(line => FakeHelper.TypeOf(line) == "ack")
            .ShouldBe(["{\"t\":\"ack\",\"seq\":1}", "{\"t\":\"ack\",\"seq\":2}", "{\"t\":\"ack\",\"seq\":3}"]);
        await using var check = TestDatabase.CreateContext();
        var refs = await check.MessageRefs.AsNoTracking().ToListAsync();
        refs.Count.ShouldBe(3);
        refs.ShouldAllBe(reference => reference.ExcludedFromAi && reference.Platform == MessagePlatform.WhatsApp);
        var notes = await check.MessageNotes.AsNoTracking().ToListAsync();
        notes.Count.ShouldBe(3);
        notes.ShouldAllBe(note => note.WithoutAi && note.GistKind == NoteGistKind.Preview && note.Importance == NotifyOnlyDefaults.AddressedImportance);
        (await check.ChatCursors.CountAsync()).ShouldBe(0);
        (await check.LlmUsageDays.CountAsync()).ShouldBe(0);
        harness.Distiller.Messages.ShouldBeEmpty();
        var stored = await harness.AccountAsync(account);
        (stored.LastSyncUtc, stored.LastError, stored.ChatBacklogBoundaryUtc, stored.ChatBacklogTaken).ShouldBe((SupervisorHarness.Now, null, null, 0));
        harness.Supervisor.Snapshot().Single().Notified.ShouldBe(3);
    }
}
