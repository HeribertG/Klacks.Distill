// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Mcp;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Klacks.Distill.Tests.Api;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The per-token pseudonym maps of MCP: one map per token and never shared; a map used within 24 hours stays (sliding), one idle for 24
/// hours is replaced; a full map (20 000 tokens, or a kind within the headroom of the last number) is replaced before the call; a rotated
/// map no longer restores the old tokens, so the call is refused; the string form prints counts only.
/// </summary>
[TestFixture]
public class McpPseudonymMapStoreTests
{
    private const string Sender = "Anna Meier";

    private static readonly PseudonymKind[] PatternKinds =
        [PseudonymKind.Mail, PseudonymKind.Phone, PseudonymKind.Url, PseudonymKind.Iban, PseudonymKind.Ahv, PseudonymKind.Reference];

    private AdjustableTimeProvider _clock = null!;
    private McpPseudonymMapStore _store = null!;
    private readonly Guid _tokenA = Guid.NewGuid();
    private readonly Guid _tokenB = Guid.NewGuid();

    [SetUp]
    public void SetUp()
    {
        _clock = new AdjustableTimeProvider(new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.Zero));
        _store = new McpPseudonymMapStore(_clock);
    }

    [Test]
    public void One_token_gets_its_own_map_every_time_and_two_tokens_never_share_one()
    {
        var first = _store.MapFor(_tokenA);

        _store.MapFor(_tokenA).ShouldBeSameAs(first);
        _store.MapFor(_tokenB).ShouldNotBeSameAs(first);
    }

    [Test]
    public void A_token_minted_for_one_token_is_unknown_to_the_other()
    {
        var minted = Session(_tokenA).PseudonymizeText(Sender);

        Session(_tokenB).RestoreValues(Arguments(minted), out var refusedForB);
        Session(_tokenA).RestoreValues(Arguments(minted), out var refusedForA);

        refusedForB.ShouldBeTrue();
        refusedForA.ShouldBeFalse();
    }

    [Test]
    public void A_map_used_within_a_day_stays_and_one_idle_for_a_day_is_replaced()
    {
        var first = _store.MapFor(_tokenA);

        _clock.Advance(TimeSpan.FromHours(McpDefaults.PseudonymMapLifetimeHours - 1));
        _store.MapFor(_tokenA).ShouldBeSameAs(first);
        _clock.Advance(TimeSpan.FromHours(McpDefaults.PseudonymMapLifetimeHours - 1));
        _store.MapFor(_tokenA).ShouldBeSameAs(first);
        _clock.Advance(TimeSpan.FromHours(McpDefaults.PseudonymMapLifetimeHours));

        _store.MapFor(_tokenA).ShouldNotBeSameAs(first);
    }

    [Test]
    public void A_map_with_the_most_tokens_is_replaced_before_the_next_call()
    {
        var first = _store.MapFor(_tokenA);
        var perKind = McpDefaults.MaxPseudonymMapTokens / PatternKinds.Length + 1;
        foreach (var kind in PatternKinds)
        {
            for (var index = 0; index < perKind; index++)
            {
                first.TokenFor(kind, $"{kind}-{index}");
            }
        }

        first.TokenCount.ShouldBeGreaterThanOrEqualTo(McpDefaults.MaxPseudonymMapTokens);
        first.HighestOrdinal.ShouldBeLessThan(PseudonymDefaults.MaxOrdinal - McpDefaults.PseudonymOrdinalHeadroom);

        _store.MapFor(_tokenA).ShouldNotBeSameAs(first);
    }

    [Test]
    public void A_kind_within_the_headroom_of_the_last_number_gets_a_new_map_before_the_call()
    {
        var first = _store.MapFor(_tokenA);
        var threshold = PseudonymDefaults.MaxOrdinal - McpDefaults.PseudonymOrdinalHeadroom;
        for (var ordinal = 1; ordinal < threshold; ordinal++)
        {
            first.TokenFor(PseudonymKind.Mail, $"v{ordinal}@example.ch");
        }

        _store.MapFor(_tokenA).ShouldBeSameAs(first);
        first.TokenFor(PseudonymKind.Mail, "last@example.ch");

        _store.MapFor(_tokenA).ShouldNotBeSameAs(first);
    }

    [Test]
    public void After_a_rotation_an_old_token_is_refused()
    {
        var minted = Session(_tokenA).PseudonymizeText(Sender);

        _store.Rotate(_tokenA);

        Session(_tokenA).RestoreValues(Arguments(minted), out var refused);
        refused.ShouldBeTrue();
    }

    [Test]
    public void The_string_form_prints_counts_only()
    {
        Session(_tokenA).PseudonymizeText(Sender);

        var text = _store.ToString();

        text.ShouldNotContain("Anna");
        text.ShouldNotContain("Meier");
        text.ShouldNotContain(_tokenA.ToString());
    }

    private PseudonymSession Session(Guid tokenId) =>
        new(PseudonymDictionary.Build([Sender], [], []), _store.MapFor(tokenId));

    private static Dictionary<string, object?> Arguments(string value) => new() { ["words"] = value };
}
