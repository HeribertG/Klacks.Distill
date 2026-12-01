// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services.Assistant;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Tests.Infrastructure;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class ToolsetMembershipGuardTests
{
    private const string Marker = "LEAKMARKER-c47d02";

    private static readonly string[] Offered = ["list_notes", "get_note"];

    private LogCapture _capture = null!;

    [SetUp]
    public void SetUp()
    {
        _capture = new LogCapture();
    }

    private static LLMFunctionCall Call(string? name) => new() { FunctionName = name! };

    private List<LLMFunctionCall> Apply(IReadOnlyList<string> offered, params LLMFunctionCall[] calls) =>
        ToolsetMembershipGuard.Apply(calls.ToList(), offered, new CapturingLogger<ToolsetMembershipGuardTests>(_capture));

    [Test]
    public void A_call_to_an_offered_skill_may_run()
    {
        var call = Call("list_notes");

        var executable = Apply(Offered, call);

        executable.ShouldHaveSingleItem().ShouldBeSameAs(call);
        call.IsRejectedOutsideToolset.ShouldBeFalse();
        call.IsOutsideToolset.ShouldBeFalse();
        call.Success.ShouldBeTrue();
    }

    [Test]
    public void The_name_is_matched_without_regard_to_case()
    {
        Apply(Offered, Call("LIST_Notes")).ShouldHaveSingleItem();
    }

    [Test]
    public void A_call_outside_the_toolset_is_rejected_with_the_instructive_result_and_does_not_run()
    {
        var allowed = Call("get_note");
        var outside = Call("delete_everything");

        var executable = Apply(Offered, outside, allowed);

        executable.ShouldHaveSingleItem().ShouldBeSameAs(allowed);
        outside.IsOutsideToolset.ShouldBeTrue();
        outside.IsRejectedOutsideToolset.ShouldBeTrue();
        outside.IsRejectedWithoutRunning.ShouldBeTrue();
        outside.Success.ShouldBeFalse();
        outside.Result.ShouldBe(ToolsetMembershipConstants.RejectedResult);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void A_call_without_a_name_is_rejected(string? name)
    {
        var call = Call(name);

        Apply(Offered, call).ShouldBeEmpty();
        call.IsRejectedOutsideToolset.ShouldBeTrue();
    }

    [Test]
    public void An_empty_toolset_rejects_every_call()
    {
        var call = Call("list_notes");

        Apply([], call).ShouldBeEmpty();
        call.IsRejectedOutsideToolset.ShouldBeTrue();
    }

    [Test]
    public void The_log_carries_a_count_and_never_the_name_the_model_chose()
    {
        Apply(Offered, Call("forged_" + Marker), Call("list_notes"));

        _capture.Messages.ShouldHaveSingleItem();
        _capture.Messages[0].ShouldContain("1");
        _capture.AllText.Where(text => text.Contains(Marker, StringComparison.Ordinal)).ShouldBeEmpty();
    }

    [Test]
    public void Nothing_is_logged_when_every_call_is_offered()
    {
        Apply(Offered, Call("list_notes"), Call("get_note"));

        _capture.Messages.ShouldBeEmpty();
    }
}
