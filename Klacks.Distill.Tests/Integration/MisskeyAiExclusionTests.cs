// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static Klacks.Distill.Tests.Integration.MisskeyPipelineRig;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A message captured while a Misskey account is notify-only never reaches a model, whatever the account is switched to later: the
/// reference carries its exclusion from the AI (set at capture, kept by the database trigger), the AI-eligible query leaves it out,
/// and only a message captured after the switch is distilled.
/// </summary>
[TestFixture]
public class MisskeyAiExclusionTests
{
    private MisskeyPipelineRig _rig = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _rig = new MisskeyPipelineRig();
        await _rig.SeedAccountAsync(SourceProcessingMode.NotifyOnly, previewEnabled: true);
    }

    [TearDown]
    public void TearDown() => _rig.Dispose();

    [Test]
    public async Task In_notify_only_every_reference_is_excluded_and_no_model_is_called()
    {
        _rig.AddMentions(1, 3);
        _rig.Add(4, "mention", visibility: "specified");
        _rig.AddChat(5);

        var result = await _rig.RunAsync();

        var references = await RefsAsync();
        references.Count.ShouldBe(5);
        references.ShouldAllBe(reference => reference.ExcludedFromAi);
        _rig.Distiller.Messages.ShouldBeEmpty();
        _rig.Distiller.DistilledExternalIds.ShouldBeEmpty();
        result.Distilled.ShouldBe(0);
        result.Notified.ShouldBe(5);
    }

    [Test]
    public async Task Switching_to_distill_does_not_make_an_old_reference_eligible()
    {
        _rig.AddMentions(1, 2);
        await _rig.RunAsync();
        await SwitchAsync(SourceProcessingMode.Distill);
        _rig.Add(3);

        await _rig.RunAsync();

        var references = await RefsAsync();
        references.Single(reference => reference.ExternalId == NoteExternalId(1)).ExcludedFromAi.ShouldBeTrue();
        references.Single(reference => reference.ExternalId == NoteExternalId(2)).ExcludedFromAi.ShouldBeTrue();
        references.Single(reference => reference.ExternalId == NoteExternalId(3)).ExcludedFromAi.ShouldBeFalse();
        _rig.Distiller.DistilledExternalIds.ShouldBe([NoteExternalId(3)]);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.AiEligible().Select(reference => reference.ExternalId).ToListAsync()).ShouldBe([NoteExternalId(3)]);
    }

    [Test]
    public async Task A_stored_notify_only_reference_is_never_read_again_for_a_model_after_the_switch()
    {
        _rig.Add(1);
        _rig.AddChat(2);
        await _rig.RunAsync();
        await using (var first = TestDatabase.CreateContext())
        {
            (await first.MessageRefs.AiEligible().CountAsync()).ShouldBe(0);
        }

        await SwitchAsync(SourceProcessingMode.Distill);
        var noteReadsBefore = _rig.Host.NoteRequests.Count;
        var messageReadsBefore = _rig.Host.MessageRequests.Count;

        await _rig.RunAsync();

        _rig.Host.NoteRequests.Count.ShouldBe(noteReadsBefore);
        _rig.Host.MessageRequests.Count.ShouldBe(messageReadsBefore);
        _rig.Distiller.Messages.ShouldBeEmpty();
    }

    private static async Task SwitchAsync(SourceProcessingMode mode)
    {
        await using var context = TestDatabase.CreateContext();
        (await new SourceAccountRepository(context).SaveProcessingModeAsync(AccountId, mode, true, true, CancellationToken.None)).ShouldBeTrue();
    }
}
