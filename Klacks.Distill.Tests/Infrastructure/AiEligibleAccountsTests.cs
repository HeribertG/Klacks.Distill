// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The database predicate on an account's effective mode agrees with <see cref="SourceProcessingRules.EffectiveMode"/> for every kind
/// and every stored mode, so a new kind of source cannot be offered to the assistant by one rule and refused by the other. The gist
/// rule releases exactly the kinds the plan names and withholds every other, also a kind added later.
/// </summary>
[TestFixture]
public class AiEligibleAccountsTests
{
    [Test]
    public void The_predicate_agrees_with_the_domain_rule_for_every_kind_and_stored_mode()
    {
        var predicate = AiEligibleAccounts.EffectiveModeIsDistill.Compile();

        foreach (var kind in Enum.GetValues<SourceKind>())
        {
            foreach (var mode in Enum.GetValues<SourceProcessingMode>())
            {
                var account = new SourceAccount { Kind = kind, ProcessingMode = mode };

                predicate(account).ShouldBe(
                    SourceProcessingRules.EffectiveMode(kind, mode) == SourceProcessingMode.Distill, $"{kind} stored as {mode}");
            }
        }
    }

    [TestCase(SourceProcessingMode.Distill, true)]
    [TestCase(SourceProcessingMode.NotifyOnly, false)]
    public void A_telegram_account_is_offered_to_the_assistant_only_when_the_owner_switched_it_to_distill(SourceProcessingMode stored, bool offered)
    {
        var account = new SourceAccount { Kind = SourceKind.Telegram, ProcessingMode = stored };

        AiEligibleAccounts.EffectiveModeIsDistill.Compile()(account).ShouldBe(offered);
    }

    [Test]
    public void Only_a_summary_a_template_and_a_content_label_are_released_as_gist()
    {
        foreach (var kind in Enum.GetValues<NoteGistKind>())
        {
            AssistantGistRule.IsReleased(kind).ShouldBe(
                kind is NoteGistKind.Summary or NoteGistKind.Template or NoteGistKind.ContentLabel, kind.ToString());
        }

        AssistantGistRule.IsReleased((NoteGistKind)(-1)).ShouldBeFalse();
        AssistantGistRule.IsReleased((NoteGistKind)int.MaxValue).ShouldBeFalse();
    }
}
