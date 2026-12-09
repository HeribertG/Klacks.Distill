// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// Keeps the MCP part of the request pipeline in <c>Program.cs</c> in its order, each call exactly once: the forwarded headers and HSTS
/// of the internet mode first (so the scheme and the client address are known before any check and refusals carry HSTS), the
/// forwarding of the local host name <c>localhost</c> to the one local address (before every check, the UI files and the sign-in, so
/// such a request gets nothing but the redirect), the request guard (cross-site,
/// origin, custom header), the MCP gate (switch 404, method 405, size 413) before the UI files, so a GET on <c>/mcp</c> never gets the UI,
/// and before the sign-in, so a scanner learns nothing while MCP is off; then sign-in, authorization and the MCP endpoint. A source scan
/// like Klacks' MCP pipeline guard, proven by bad samples.
/// </summary>
[TestFixture]
public class McpPipelineOrderGuardTests
{
    private const string ProgramFile = "Program.cs";
    private const int CanonicalHostIndex = 2;
    private const int RequestGuardIndex = 3;
    private const int GateIndex = 4;

    private static readonly string[] OrderedCalls =
    [
        "app.UseDistillForwardedHeaders();",
        "app.UseDistillHsts();",
        "app.UseMiddleware<CanonicalLocalHostMiddleware>();",
        "app.UseMiddleware<RequestGuardMiddleware>();",
        "app.UseMiddleware<McpGateMiddleware>();",
        "app.UseDistillUiFiles(",
        "app.UseAuthentication();",
        "app.UseAuthorization();",
        "app.UseRateLimiter();",
        "app.MapDistillMcp();",
    ];

    [Test]
    public void Program_runs_guard_gate_ui_files_sign_in_authorization_and_the_endpoint_in_this_order()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), ProgramFile));

        Violations(source).ShouldBeEmpty();
    }

    [Test]
    public void The_guard_detects_the_gate_after_the_ui_files()
    {
        Violations(string.Join('\n', Swapped(GateIndex, GateIndex + 1))).ShouldNotBeEmpty();
    }

    [Test]
    public void The_guard_detects_the_forwarded_headers_after_the_request_guard()
    {
        Violations(string.Join('\n', Swapped(0, RequestGuardIndex))).ShouldNotBeEmpty();
    }

    [Test]
    public void The_guard_detects_the_canonical_host_forwarding_after_the_ui_files()
    {
        Violations(string.Join('\n', Swapped(CanonicalHostIndex, GateIndex + 1))).ShouldNotBeEmpty();
    }

    [Test]
    public void The_guard_detects_a_missing_or_doubled_call()
    {
        Violations(string.Join('\n', OrderedCalls.Where(call => call != OrderedCalls[GateIndex]))).ShouldNotBeEmpty();
        Violations(string.Join('\n', OrderedCalls.Append(OrderedCalls[GateIndex]))).ShouldNotBeEmpty();
    }

    private static string[] Swapped(int first, int second)
    {
        var calls = OrderedCalls.ToArray();
        (calls[first], calls[second]) = (calls[second], calls[first]);
        return calls;
    }

    private static List<string> Violations(string source)
    {
        var violations = new List<string>();
        var previous = -1;
        foreach (var call in OrderedCalls)
        {
            var first = source.IndexOf(call, StringComparison.Ordinal);
            if (first < 0)
            {
                violations.Add($"missing: {call}");
                continue;
            }

            if (source.IndexOf(call, first + call.Length, StringComparison.Ordinal) >= 0)
            {
                violations.Add($"more than once: {call}");
            }

            if (first < previous)
            {
                violations.Add($"out of order: {call}");
            }

            previous = first;
        }

        return violations;
    }
}
