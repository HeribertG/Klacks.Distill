// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The one source of a skill's JSON schema: the chat function description keeps the shapes the catalogue always produced, and the
/// MCP input schema is the same parameters wrapped as a JSON-schema object that refuses unknown arguments.
/// </summary>
[TestFixture]
public class AssistantSkillSchemaBuilderTests
{
    private const int ExpectedMaxIdItems = 20;

    private static FakeAssistantSkill Skill(params SkillParameter[] parameters) =>
        new("sample_skill", _ => SkillResult.Ok(null), parameters);

    [Test]
    public void A_string_integer_and_boolean_parameter_carry_their_type_and_description()
    {
        var function = AssistantSkillSchemaBuilder.Describe(Skill(
            new SkillParameter("words", "Search words", SkillParameterType.String, true),
            new SkillParameter("take", "How many", SkillParameterType.Integer, false),
            new SkillParameter("done", "Done or not", SkillParameterType.Boolean, false)));

        Schema(function.Parameters["words"]).ShouldBe(new Dictionary<string, object> { ["type"] = "string", ["description"] = "Search words" });
        Schema(function.Parameters["take"]).ShouldBe(new Dictionary<string, object> { ["type"] = "integer", ["description"] = "How many" });
        Schema(function.Parameters["done"]).ShouldBe(new Dictionary<string, object> { ["type"] = "boolean", ["description"] = "Done or not" });
    }

    [Test]
    public void A_date_parameter_is_a_string_with_the_date_format()
    {
        var function = AssistantSkillSchemaBuilder.Describe(Skill(new SkillParameter("on", "Day", SkillParameterType.Date, false)));

        Schema(function.Parameters["on"]).ShouldBe(new Dictionary<string, object> { ["type"] = "string", ["description"] = "Day", ["format"] = "date" });
    }

    [Test]
    public void An_enum_parameter_lists_its_values_and_one_without_values_lists_none()
    {
        var function = AssistantSkillSchemaBuilder.Describe(Skill(
            new SkillParameter("state", "State", SkillParameterType.Enum, true, ["open", "done"]),
            new SkillParameter("empty", "Nothing", SkillParameterType.Enum, false, [])));

        var state = Schema(function.Parameters["state"]);
        state["type"].ShouldBe("string");
        state["enum"].ShouldBeAssignableTo<IEnumerable<string>>().ShouldBe(["open", "done"]);
        Schema(function.Parameters["empty"]).ContainsKey("enum").ShouldBeFalse();
    }

    [Test]
    public void An_id_list_parameter_is_an_array_of_strings_with_one_to_twenty_items()
    {
        var function = AssistantSkillSchemaBuilder.Describe(Skill(new SkillParameter("note_ids", "Ids", SkillParameterType.IdList, true)));

        var ids = Schema(function.Parameters["note_ids"]);
        ids["type"].ShouldBe("array");
        ids["description"].ShouldBe("Ids");
        ids["items"].ShouldBeOfType<Dictionary<string, object>>()["type"].ShouldBe("string");
        ids["minItems"].ShouldBe(1);
        ids["maxItems"].ShouldBe(ExpectedMaxIdItems);
    }

    [Test]
    public void The_function_carries_the_name_the_description_and_the_required_parameters_in_order()
    {
        var function = AssistantSkillSchemaBuilder.Describe(Skill(
            new SkillParameter("b", "B", SkillParameterType.String, true),
            new SkillParameter("a", "A", SkillParameterType.String, false),
            new SkillParameter("c", "C", SkillParameterType.String, true)));

        function.Name.ShouldBe("sample_skill");
        function.Description.ShouldBe("A fake skill.");
        function.Parameters.Keys.ShouldBe(["b", "a", "c"]);
        function.RequiredParameters.ShouldBe(["b", "c"]);
    }

    [Test]
    public void The_input_schema_is_an_object_that_lists_the_parameters_requires_the_required_ones_and_refuses_the_rest()
    {
        var schema = AssistantSkillSchemaBuilder.InputSchema(Skill(
            new SkillParameter("state", "State", SkillParameterType.Enum, true, ["open", "done"]),
            new SkillParameter("take", "How many", SkillParameterType.Integer, false)));

        schema.GetProperty("type").GetString().ShouldBe("object");
        schema.GetProperty("additionalProperties").ValueKind.ShouldBe(JsonValueKind.False);
        schema.GetProperty("required").EnumerateArray().Select(item => item.GetString()).ShouldBe(["state"]);
        var properties = schema.GetProperty("properties");
        properties.EnumerateObject().Select(property => property.Name).ShouldBe(["state", "take"]);
        properties.GetProperty("state").GetProperty("enum").EnumerateArray().Select(item => item.GetString()).ShouldBe(["open", "done"]);
        properties.GetProperty("take").GetProperty("type").GetString().ShouldBe("integer");
    }

    [Test]
    public void A_skill_without_parameters_gives_an_empty_object_schema_without_a_required_list()
    {
        var schema = AssistantSkillSchemaBuilder.InputSchema(Skill());

        schema.GetProperty("type").GetString().ShouldBe("object");
        schema.GetProperty("properties").EnumerateObject().ShouldBeEmpty();
        schema.TryGetProperty("required", out _).ShouldBeFalse();
    }

    private static Dictionary<string, object> Schema(object value) => value.ShouldBeOfType<Dictionary<string, object>>();
}
