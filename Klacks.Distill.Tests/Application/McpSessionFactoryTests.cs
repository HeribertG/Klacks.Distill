// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Mcp;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Klacks.Distill.Tests.Api;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The masking of an MCP call follows the token alone: a masked token masks with a freshly built dictionary and the token's map, whatever
/// model the owner's assistant uses (the factory cannot even see it); only an unmasked token gets the pass-through session, and its
/// results are still cleaned of format characters; an unknown masking value masks.
/// </summary>
[TestFixture]
public class McpSessionFactoryTests
{
    private const string Sender = "Anna Meier";

    private IPseudonymDictionarySource _source = null!;
    private McpPseudonymMapStore _store = null!;
    private McpSessionFactory _factory = null!;

    [SetUp]
    public void SetUp()
    {
        _source = Substitute.For<IPseudonymDictionarySource>();
        _source.BuildAsync(Arg.Any<CancellationToken>()).Returns(_ => PseudonymDictionary.Build([Sender], [], []));
        _store = new McpPseudonymMapStore(new AdjustableTimeProvider(new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.Zero)));
        _factory = new McpSessionFactory(_source, _store);
    }

    [Test]
    public void The_factory_depends_on_no_model_resolver()
    {
        typeof(McpSessionFactory).GetConstructors().SelectMany(constructor => constructor.GetParameters())
            .Select(parameter => parameter.ParameterType)
            .ShouldBe([typeof(IPseudonymDictionarySource), typeof(McpPseudonymMapStore)]);
    }

    [Test]
    public async Task A_masked_token_masks_and_keeps_its_tokens_over_two_calls()
    {
        var tokenId = Guid.NewGuid();

        var first = await _factory.CreateAsync(tokenId, McpMasking.Masked, CancellationToken.None);
        var second = await _factory.CreateAsync(tokenId, McpMasking.Masked, CancellationToken.None);

        first.IsActive.ShouldBeTrue();
        var minted = first.PseudonymizeText(Sender);
        minted.ShouldNotContain("Meier");
        second.PseudonymizeText(Sender).ShouldBe(minted);
        second.RestoreText(minted).ShouldBe(Sender);
        await _source.Received(2).BuildAsync(CancellationToken.None);
    }

    [Test]
    public async Task An_unknown_masking_value_masks()
    {
        var session = await _factory.CreateAsync(Guid.NewGuid(), (McpMasking)7, CancellationToken.None);

        session.IsActive.ShouldBeTrue();
    }

    [Test]
    public async Task An_unmasked_token_passes_names_through_but_format_characters_are_still_removed()
    {
        var session = await _factory.CreateAsync(Guid.NewGuid(), McpMasking.Unmasked, CancellationToken.None);

        session.ShouldBeOfType<PassThroughPseudonymSession>();
        var masked = AssistantResultMasker.Mask(new { Summary = "Anna​ Meier" }, distillAuthored: false, session);
        var summary = masked!["summary"]!.GetValue<string>();
        summary.ShouldNotContain("​");
        summary.ShouldContain("Meier");
        await _source.DidNotReceive().BuildAsync(Arg.Any<CancellationToken>());
    }
}
