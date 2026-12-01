// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class SkillParameterReaderTests
{
    private static readonly Guid SomeId = Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e");

    private static Dictionary<string, object?> FromJson(string json) =>
        JsonSerializer.Deserialize<Dictionary<string, object?>>(json)!;

    [Test]
    public void A_json_string_is_read_as_text()
    {
        SkillParameterReader.Read<string>(FromJson("""{"words":"invoice"}"""), "words").ShouldBe("invoice");
    }

    [Test]
    public void A_json_number_is_read_as_an_integer()
    {
        SkillParameterReader.Read<int>(FromJson("""{"take":5}"""), "take").ShouldBe(5);
    }

    [Test]
    public void A_numeric_string_is_read_as_an_integer()
    {
        SkillParameterReader.Read<int>(FromJson("""{"take":"7"}"""), "take").ShouldBe(7);
    }

    [Test]
    public void A_json_boolean_is_read_as_a_boolean()
    {
        SkillParameterReader.Read<bool>(FromJson("""{"hasDeadline":true}"""), "hasDeadline").ShouldBeTrue();
    }

    [Test]
    public void A_guid_string_is_read_as_a_guid()
    {
        SkillParameterReader.Read<Guid>(FromJson($$"""{"id":"{{SomeId}}"}"""), "id").ShouldBe(SomeId);
    }

    [Test]
    public void An_iso_date_is_read_as_a_date()
    {
        SkillParameterReader.Read<DateOnly>(FromJson("""{"since":"2026-12-01"}"""), "since").ShouldBe(new DateOnly(2026, 12, 1));
    }

    [TestCase("12.01.2026")]
    [TestCase("yesterday")]
    [TestCase("2026-13-40")]
    public void A_date_that_is_not_iso_gives_the_default(string text)
    {
        var fallback = new DateOnly(2000, 1, 1);

        SkillParameterReader.Read(FromJson($$"""{"since":"{{text}}"}"""), "since", fallback).ShouldBe(fallback);
    }

    [Test]
    public void A_missing_or_null_argument_gives_the_default()
    {
        var parameters = FromJson("""{"take":null}""");

        SkillParameterReader.Read(parameters, "take", 20).ShouldBe(20);
        SkillParameterReader.Read(parameters, "absent", 20).ShouldBe(20);
    }

    [Test]
    public void A_value_that_cannot_be_converted_gives_the_default()
    {
        SkillParameterReader.Read(FromJson("""{"take":"many"}"""), "take", 20).ShouldBe(20);
        SkillParameterReader.Read(FromJson("""{"id":"not-a-guid"}"""), "id", SomeId).ShouldBe(SomeId);
    }

    [Test]
    public void A_clr_value_that_already_has_the_type_is_returned_as_it_is()
    {
        var parameters = new Dictionary<string, object?> { ["take"] = 9 };

        SkillParameterReader.Read<int>(parameters, "take").ShouldBe(9);
    }
}
