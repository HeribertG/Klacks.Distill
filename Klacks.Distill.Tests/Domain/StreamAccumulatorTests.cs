// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services.Assistant;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class StreamAccumulatorTests
{
    private const string Marker = "LEAKMARKER-2b8e41";

    [Test]
    public void Deltas_of_one_index_assemble_one_call_with_parsed_arguments()
    {
        var accumulator = new StreamAccumulator();
        accumulator.AppendToolCallDelta(0, "list_", string.Empty);
        accumulator.AppendToolCallDelta(0, "notes", "{\"state\":");
        accumulator.AppendToolCallDelta(0, null, "\"open\",\"take\":5}");

        accumulator.FinalizeFunctionCalls();

        accumulator.HasFunctionCalls.ShouldBeTrue();
        var call = accumulator.FunctionCalls.ShouldHaveSingleItem();
        call.FunctionName.ShouldBe("list_notes");
        call.Parameters.Keys.ShouldBe(["state", "take"]);
    }

    [Test]
    public void Two_indices_stay_two_calls_in_index_order()
    {
        var accumulator = new StreamAccumulator();
        accumulator.AppendToolCallDelta(1, "get_note", "{\"id\":\"abc\"}");
        accumulator.AppendToolCallDelta(0, "list_notes", "{}");

        accumulator.FinalizeFunctionCalls();

        accumulator.FunctionCalls.Select(call => call.FunctionName).ShouldBe(["list_notes", "get_note"]);
    }

    [Test]
    public void A_delta_without_a_name_never_becomes_a_call()
    {
        var accumulator = new StreamAccumulator();
        accumulator.AppendToolCallDelta(0, null, "{}");

        accumulator.FinalizeFunctionCalls();

        accumulator.HasFunctionCalls.ShouldBeFalse();
    }

    [Test]
    public void Arguments_that_are_not_json_give_empty_parameters_and_are_not_logged()
    {
        var capture = new LogCapture();
        var accumulator = new StreamAccumulator(new CapturingLogger<StreamAccumulator>(capture));
        accumulator.AppendToolCallDelta(0, "list_notes", "{\"state\": " + Marker);

        accumulator.FinalizeFunctionCalls();

        accumulator.FunctionCalls.ShouldHaveSingleItem().Parameters.ShouldBeEmpty();
        capture.Messages.ShouldNotBeEmpty();
        capture.AllText.Where(text => text.Contains(Marker, StringComparison.Ordinal)).ShouldBeEmpty();
    }

    [Test]
    public void A_function_name_chosen_by_the_model_is_not_logged()
    {
        var capture = new LogCapture();
        var accumulator = new StreamAccumulator(new CapturingLogger<StreamAccumulator>(capture));
        accumulator.AppendToolCallDelta(0, Marker, "{broken");

        accumulator.FinalizeFunctionCalls();

        capture.Messages.ShouldNotBeEmpty();
        capture.AllText.Where(text => text.Contains(Marker, StringComparison.Ordinal)).ShouldBeEmpty();
    }

    [Test]
    public void Content_is_collected_in_order()
    {
        var accumulator = new StreamAccumulator();
        accumulator.AppendContent("Looking");
        accumulator.AppendContent(" up notes");

        accumulator.AccumulatedContent.ShouldBe("Looking up notes");
    }
}
