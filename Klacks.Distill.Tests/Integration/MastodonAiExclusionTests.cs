// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static Klacks.Distill.Tests.Integration.MastodonPipelineRig;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A message captured while a Mastodon account is notify-only never reaches a model, whatever the account is switched to later: the
/// reference carries its exclusion from the AI (set at capture, kept by the database trigger), the AI-eligible query leaves it out,
/// and only a message captured after the switch is distilled.
/// </summary>
[TestFixture]
public class MastodonAiExclusionTests
{
    private MastodonPipelineRig _rig = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _rig = new MastodonPipelineRig();
        await _rig.SeedAccountAsync(SourceProcessingMode.NotifyOnly, previewEnabled: true);
    }

    [TearDown]
    public void TearDown() => _rig.Dispose();

    [Test]
    public async Task In_notify_only_every_reference_is_excluded_from_ai_and_no_model_is_called()
    {
        _rig.AddMentions(1, 3);
        _rig.Server.Add(Note(4, visibility: "direct"));

        var result = await _rig.RunAsync();

        var references = await RefsAsync();
        references.Count.ShouldBe(4);
        references.ShouldAllBe(reference => reference.ExcludedFromAi);
        _rig.Distiller.Messages.ShouldBeEmpty();
        _rig.Distiller.DistilledExternalIds.ShouldBeEmpty();
        result.Distilled.ShouldBe(0);
        result.Notified.ShouldBe(4);
    }

    [Test]
    public async Task Switching_to_distill_does_not_make_an_existing_reference_eligible()
    {
        _rig.AddMentions(1, 2);
        await _rig.RunAsync();
        await SwitchAsync(SourceProcessingMode.Distill);
        _rig.Server.Add(Note(3));

        await _rig.RunAsync();

        var references = await RefsAsync();
        references.Single(reference => reference.ExternalId == ExternalId(1)).ExcludedFromAi.ShouldBeTrue();
        references.Single(reference => reference.ExternalId == ExternalId(2)).ExcludedFromAi.ShouldBeTrue();
        references.Single(reference => reference.ExternalId == ExternalId(3)).ExcludedFromAi.ShouldBeFalse();
        _rig.Distiller.DistilledExternalIds.ShouldBe([ExternalId(3)]);
    }

    [Test]
    public async Task The_ai_eligible_query_returns_no_notify_only_mastodon_reference()
    {
        _rig.AddMentions(1, 2);
        await _rig.RunAsync();
        await using (var first = TestDatabase.CreateContext())
        {
            (await first.MessageRefs.AiEligible().CountAsync()).ShouldBe(0);
        }

        await SwitchAsync(SourceProcessingMode.Distill);
        _rig.Server.Add(Note(3));
        await _rig.RunAsync();

        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.AiEligible().Select(reference => reference.ExternalId).ToListAsync()).ShouldBe([ExternalId(3)]);
    }

    [Test]
    public async Task A_stored_notify_only_reference_is_never_read_again_for_a_model_after_the_switch()
    {
        _rig.Server.Add(Note(1));
        await _rig.RunAsync();
        await SwitchAsync(SourceProcessingMode.Distill);
        var requestsBefore = _rig.Server.Handler.RequestsFor(FakeMastodonServer.OnePathPrefix + Id(1)).Count;

        await _rig.RunAsync();

        _rig.Server.Handler.RequestsFor(FakeMastodonServer.OnePathPrefix + Id(1)).Count.ShouldBe(requestsBefore);
        _rig.Distiller.Messages.ShouldBeEmpty();
    }

    private static async Task SwitchAsync(SourceProcessingMode mode)
    {
        await using var context = TestDatabase.CreateContext();
        (await new SourceAccountRepository(context).SaveProcessingModeAsync(AccountId, mode, true, true, CancellationToken.None)).ShouldBeTrue();
    }
}
