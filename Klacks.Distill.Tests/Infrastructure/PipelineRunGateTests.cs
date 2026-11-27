// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Background;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class PipelineRunGateTests
{
    private PipelineRunGate _gate = null!;

    [SetUp]
    public void SetUp() => _gate = new PipelineRunGate();

    [Test]
    public void The_first_caller_enters_and_a_second_caller_is_turned_away_while_the_first_runs()
    {
        using var first = _gate.TryEnter();

        first.ShouldNotBeNull();
        _gate.TryEnter().ShouldBeNull();
    }

    [Test]
    public void The_gate_is_free_again_after_the_lease_is_disposed()
    {
        _gate.TryEnter()!.Dispose();

        using var second = _gate.TryEnter();

        second.ShouldNotBeNull();
    }

    [Test]
    public void Disposing_a_lease_twice_does_not_free_the_gate_for_a_later_holder()
    {
        var first = _gate.TryEnter()!;
        first.Dispose();
        using var second = _gate.TryEnter();

        first.Dispose();

        second.ShouldNotBeNull();
        _gate.TryEnter().ShouldBeNull();
    }

    [Test]
    public void The_gate_reports_running_exactly_while_a_lease_is_held()
    {
        _gate.IsRunning.ShouldBeFalse();
        var lease = _gate.TryEnter()!;
        _gate.IsRunning.ShouldBeTrue();
        lease.Dispose();
        _gate.IsRunning.ShouldBeFalse();
    }
}
