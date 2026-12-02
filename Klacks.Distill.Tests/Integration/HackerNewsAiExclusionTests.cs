// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static Klacks.Distill.Tests.Integration.HackerNewsPipelineRig;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A reply captured while a Hacker News account is notify-only never reaches a model, whatever the account is switched to later.
/// </summary>
[TestFixture]
public class HackerNewsAiExclusionTests
{
    private HackerNewsPipelineRig _rig = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _rig = new HackerNewsPipelineRig();
        await _rig.SeedAccountAsync(SourceProcessingMode.NotifyOnly, previewEnabled: true);
    }

    [TearDown]
    public void TearDown() => _rig.Dispose();

    [Test]
    public async Task In_notify_only_every_reference_is_excluded_and_no_model_is_called()
    {
        _rig.AddStoryWithReplies(1, 3);

        var result = await _rig.RunAsync();

        var references = await RefsAsync();
        references.Count.ShouldBe(3);
        references.ShouldAllBe(reference => reference.ExcludedFromAi);
        _rig.Distiller.Messages.ShouldBeEmpty();
        result.Distilled.ShouldBe(0);
        result.Notified.ShouldBe(3);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.AiEligible().CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Switching_to_distill_does_not_make_an_old_reference_eligible()
    {
        _rig.AddStoryWithReplies(1, 2);
        await _rig.RunAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            (await new SourceAccountRepository(context).SaveProcessingModeAsync(
                AccountId, SourceProcessingMode.Distill, true, true, CancellationToken.None)).ShouldBeTrue();
        }

        _rig.AddStoryWithReplies(1, 3);

        await _rig.RunAsync();

        var references = await RefsAsync();
        references.Single(reference => reference.ExternalId == ExternalId(1)).ExcludedFromAi.ShouldBeTrue();
        references.Single(reference => reference.ExternalId == ExternalId(2)).ExcludedFromAi.ShouldBeTrue();
        references.Single(reference => reference.ExternalId == ExternalId(3)).ExcludedFromAi.ShouldBeFalse();
        _rig.Distiller.DistilledExternalIds.ShouldBe([ExternalId(3)]);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.AiEligible().Select(reference => reference.ExternalId).ToListAsync()).ShouldBe([ExternalId(3)]);
    }
}
