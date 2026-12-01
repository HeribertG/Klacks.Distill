// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class SkillParameterTypeValidatorTests
{
    private const string Marker = "LEAKMARKER-91ac3e";

    private static readonly IReadOnlyList<SkillParameter> Declared =
    [
        new("take", "How many", SkillParameterType.Integer, false),
        new("hasDeadline", "Only notes with a deadline", SkillParameterType.Boolean, false),
        new("since", "Received since", SkillParameterType.Date, false),
        new("state", "Note state", SkillParameterType.Enum, false, EnumValues: ["open", "done"]),
        new("id", "Note id", SkillParameterType.String, true),
    ];

    private static IReadOnlyList<string> Validate(string json) =>
        SkillParameterTypeValidator.Validate(Declared, JsonSerializer.Deserialize<Dictionary<string, object?>>(json)!);

    [Test]
    public void Values_of_the_declared_types_pass()
    {
        Validate("""{"id":"abc","take":5,"hasDeadline":true,"since":"2026-12-01","state":"open"}""").ShouldBeEmpty();
    }

    [Test]
    public void A_numeric_string_passes_for_an_integer()
    {
        Validate("""{"id":"abc","take":"5"}""").ShouldBeEmpty();
    }

    [TestCase("""{"id":"abc","take":"many"}""", "take")]
    [TestCase("""{"id":"abc","take":5.5}""", "take")]
    [TestCase("""{"id":"abc","hasDeadline":"maybe"}""", "hasDeadline")]
    [TestCase("""{"id":"abc","since":"12.01.2026"}""", "since")]
    [TestCase("""{"id":"abc","state":"archived"}""", "state")]
    public void A_value_of_the_wrong_type_is_refused_and_names_its_parameter(string json, string parameter)
    {
        var errors = Validate(json);

        errors.ShouldHaveSingleItem().ShouldContain($"'{parameter}'");
    }

    [Test]
    public void An_enum_value_is_matched_without_regard_to_case()
    {
        Validate("""{"id":"abc","state":"DONE"}""").ShouldBeEmpty();
    }

    [Test]
    public void A_missing_or_empty_required_parameter_is_refused()
    {
        Validate("{}").ShouldHaveSingleItem().ShouldContain("'id'");
        Validate("""{"id":null}""").ShouldHaveSingleItem().ShouldContain("'id'");
        Validate("""{"id":"  "}""").ShouldHaveSingleItem().ShouldContain("'id'");
    }

    [Test]
    public void The_refusal_never_echoes_the_received_value()
    {
        var errors = Validate($$"""{"id":"abc","take":"{{Marker}}","state":"{{Marker}}","since":"{{Marker}}"}""");

        errors.Count.ShouldBe(3);
        errors.Where(error => error.Contains(Marker, StringComparison.Ordinal)).ShouldBeEmpty();
    }

    [Test]
    public void An_undeclared_parameter_is_ignored()
    {
        Validate("""{"id":"abc","other":"x"}""").ShouldBeEmpty();
    }
}
