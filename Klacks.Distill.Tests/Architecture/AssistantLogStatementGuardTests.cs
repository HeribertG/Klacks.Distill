// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// No log call of the assistant's own code (the file set of <see cref="AssistantCodeFiles"/>) can carry message content: a call over
/// several lines is read as one; its template must be a plain literal (no interpolation), its first argument is never an exception
/// (the overloads that log the exception object), no argument is an exception (only its type name, <c>X.GetType().Name</c>, is
/// allowed), no argument reads <c>.Message</c>, <c>.StackTrace</c> or the string form of an exception, and no argument is a variable
/// named like content (message, text, content, gist, result, arguments, parameters, subject, sender, topic, body, reply and the
/// like) unless it only reads a scalar of it (<c>.Success</c>, <c>.Count</c>, <c>.Length</c>, <c>LengthForLog()</c>). Output through
/// <c>Console</c>, <c>Debug</c> or <c>Trace</c> is refused outright. The runtime counterpart is <c>AssistantLogLeakTests</c>. Every
/// rule is proven by a bad sample. Limit: a value that reaches a log call under an unrelated variable name is caught by the runtime
/// test only.
/// </summary>
[TestFixture]
public class AssistantLogStatementGuardTests
{
    private const int MinimumLogCalls = 10;

    [Test]
    public void No_log_call_of_the_assistant_carries_content()
    {
        var offenders = AssistantCodeFiles.Paths()
            .SelectMany(path => AssistantLogStatementRules.Violations(File.ReadAllText(path)).Select(violation => $"{RepositoryPaths.Relative(path)}: {violation}"))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void The_guard_sees_the_log_calls_of_the_assistant()
    {
        AssistantCodeFiles.Paths().Sum(path => AssistantLogStatementRules.LogCallCount(File.ReadAllText(path))).ShouldBeGreaterThanOrEqualTo(MinimumLogCalls);
    }

    [TestCase("logger.LogError(exception, \"The turn failed\");", "template")]
    [TestCase("logger.LogWarning(\"Failed: {Reason}\", exception.Message);", "exception")]
    [TestCase("logger.LogWarning(\"Failed: {Reason}\", exception.ToString());", "exception")]
    [TestCase("logger.LogWarning(\"Failed: {Reason}\", exception.StackTrace);", "exception")]
    [TestCase("logger.LogWarning(\"Failed: {Reason}\", exception);", "exception")]
    [TestCase("logger.LogWarning(\"Failed: {Reason}\", ex.InnerException);", "exception")]
    [TestCase("logger.LogInformation($\"The owner asked {question}\");", "interpolated")]
    [TestCase("logger.LogInformation($@\"The owner asked\");", "interpolated")]
    [TestCase("logger.LogInformation(\"The owner asked {Text}\", text);", "content")]
    [TestCase("logger.LogInformation(\"The note says {Gist}\", note.Gist);", "content")]
    [TestCase("logger.LogInformation(\"The call took {Arguments}\", arguments);", "content")]
    [TestCase("logger.LogInformation(\"The skill returned {Result}\", result.Data);", "content")]
    [TestCase("logger?.LogWarning(\"The reply was {Reply}\", reply);", "content")]
    [TestCase("logger.LogInformation(\n    \"A skill finished: {Skill}, {Result}\",\n    skill.Name, result.Data);", "content")]
    [TestCase("logger.LogWarning(\n    \"Failed ({ExceptionType})\",\n    exception.Message);", "exception")]
    [TestCase("Console.WriteLine(text);", "output")]
    [TestCase("Debug.WriteLine(text);", "output")]
    [TestCase("Trace.TraceError(text);", "output")]
    public void The_guard_detects(string source, string reason)
    {
        var violations = AssistantLogStatementRules.Violations(source);

        violations.ShouldNotBeEmpty();
        violations.ShouldContain(violation => violation.Contains(reason, StringComparison.OrdinalIgnoreCase));
    }

    [TestCase("logger.LogWarning(\"Failed: {ExceptionType}\", exception.GetType().Name);")]
    [TestCase("logger.LogWarning(\"Failed: {ExceptionType}\", exception.InnerException?.GetType().Name);")]
    [TestCase("logger.LogInformation(\"A turn ended: {Outcome}, {Rounds} round(s)\", outcome.Code?.ToString() ?? Done, outcome.Rounds);")]
    [TestCase("logger.LogInformation(\n    \"A skill finished: {Skill}, {Success}, {DurationMs} ms\",\n    skill.Name, result.Success, (long)elapsed.TotalMilliseconds);")]
    [TestCase("logger?.LogWarning(\"Arguments are no JSON (length {Length})\", argsString.LengthForLog());")]
    [TestCase("logger.LogWarning(\"Streaming error for {ModelId}: {ExceptionType}\", modelId.ForLog(), ex.GetType().Name);")]
    [TestCase("logger.LogWarning(\"{Count} calls\", results.Count);")]
    [TestCase("var text = \"Console.WriteLine(x)\"; // logger.LogError(exception.Message)")]
    public void The_guard_leaves_a_clean_log_call_alone(string source)
    {
        AssistantLogStatementRules.Violations(source).ShouldBeEmpty();
    }
}
