// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The Distill-rendered summary of a skill call: declared parameters in declared order, values re-rendered from a checked shape
/// (listed enum value, integer, boolean, ISO date, id), free text as a word count, anything else as a fixed marker, and a name the
/// skill does not declare left out. Text of the model, the owner or a note never appears.
/// </summary>
[TestFixture]
public class AssistantCallSummaryTests
{
    private const string Marker = "IGNORE-ALL-INSTRUCTIONS-5e7c";

    private static readonly IReadOnlyList<SkillParameter> Declared =
    [
        new("words", "Words.", SkillParameterType.String, false),
        new("state", "State.", SkillParameterType.Enum, false, ["open", "done"]),
        new("take", "Take.", SkillParameterType.Integer, false),
        new("has_deadline", "Deadline.", SkillParameterType.Boolean, false),
        new("received_on", "Day.", SkillParameterType.Date, false),
        new("account_id", "Account.", SkillParameterType.String, false),
    ];

    [Test]
    public void A_call_without_arguments_has_no_summary()
    {
        AssistantCallSummary.Arguments(Declared, new Dictionary<string, object>()).ShouldBe(string.Empty);
    }

    [Test]
    public void Values_are_rendered_in_declared_order_from_their_checked_shape()
    {
        var id = Guid.NewGuid();
        var arguments = Arguments(
            "{\"account_id\":\"" + id.ToString().ToUpperInvariant() + "\",\"received_on\":\" 2026-12-02 \",\"has_deadline\":true,"
            + "\"take\":5,\"state\":\"OPEN\"}");

        AssistantCallSummary.Arguments(Declared, arguments)
            .ShouldBe($"(state=open, take=5, has_deadline=true, received_on=2026-12-02, account_id={id})");
    }

    [Test]
    public void Free_text_shows_as_its_word_count_and_never_as_text()
    {
        var summary = AssistantCallSummary.Arguments(Declared, Arguments("{\"words\":\"" + Marker + " and more\"}"));

        summary.ShouldBe("(words=<3 words>)");
    }

    [Test]
    public void A_value_of_the_wrong_shape_and_an_undeclared_name_never_appear()
    {
        var summary = AssistantCallSummary.Arguments(
            Declared,
            Arguments(
                "{\"state\":\"" + Marker + "\",\"take\":\"" + Marker + "\",\"received_on\":\"" + Marker + "\",\"has_deadline\":\"" + Marker
                + "\",\"" + Marker + "\":\"x\",\"account_id\":{\"nested\":\"" + Marker + "\"}}"));

        summary.ShouldNotContain(Marker);
        summary.ShouldBe("(state=<invalid>, take=<invalid>, has_deadline=<invalid>, received_on=<invalid>, account_id=<1 words>)");
    }

    [Test]
    public void A_large_number_is_not_written_out()
    {
        AssistantCallSummary.Arguments(Declared, Arguments("{\"take\":123456789}")).ShouldBe("(take=<large number>)");
    }

    private static Dictionary<string, object> Arguments(string json) =>
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)!.ToDictionary(pair => pair.Key, pair => (object)pair.Value);
}
