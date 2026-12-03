// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The one single-call check chain the chat runner and the MCP bridge share: restore the arguments through the session, check them
/// against the declared parameters, run the skill, and turn every failure into a fixed code that never carries a message or a value.
/// </summary>
[TestFixture]
public class AssistantSkillInvokerTests
{
    private const string SecretValue = "a-secret-value-the-details-must-not-echo";

    private static readonly IReadOnlyDictionary<string, object?> NoArguments = new Dictionary<string, object?>();

    private readonly AssistantSkillInvoker _invoker = new(NullLogger.Instance);

    [Test]
    public async Task A_valid_call_returns_the_result_of_the_skill()
    {
        var skill = new FakeAssistantSkill("sample_skill", _ => SkillResult.Ok("answer"));

        var invocation = await _invoker.InvokeAsync(skill, NoArguments, new PassThroughPseudonymSession(), CancellationToken.None);

        invocation.Result.Success.ShouldBeTrue();
        invocation.Result.Data.ShouldBe("answer");
        invocation.Details.ShouldBeEmpty();
        invocation.PseudonymRefused.ShouldBeFalse();
        skill.Calls.Count.ShouldBe(1);
    }

    [Test]
    public async Task The_skill_gets_the_restored_arguments()
    {
        var skill = new FakeAssistantSkill(
            "sample_skill", _ => SkillResult.Ok(null), [new SkillParameter("words", "Words", SkillParameterType.String, true)]);
        var session = SessionRestoringTo(new Dictionary<string, object?> { ["words"] = "restored" }, refused: false);

        await _invoker.InvokeAsync(skill, new Dictionary<string, object?> { ["words"] = "NAME-0001" }, session, CancellationToken.None);

        skill.Calls.ShouldHaveSingleItem()["words"].ShouldBe("restored");
    }

    [Test]
    public async Task A_token_the_session_never_minted_refuses_the_call_before_the_skill_runs()
    {
        var skill = new FakeAssistantSkill("sample_skill", _ => SkillResult.Ok(null));
        var session = SessionRestoringTo(NoArguments, refused: true);

        var invocation = await _invoker.InvokeAsync(skill, NoArguments, session, CancellationToken.None);

        invocation.PseudonymRefused.ShouldBeTrue();
        invocation.Result.Success.ShouldBeFalse();
        invocation.Result.ErrorCode.ShouldBe(AssistantSkillErrors.PseudonymRefused);
        skill.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task Arguments_that_cannot_be_restored_give_an_invalid_parameter_failure()
    {
        var skill = new FakeAssistantSkill("sample_skill", _ => SkillResult.Ok(null));
        var session = Substitute.For<IPseudonymSession>();
        session.RestoreValues(Arg.Any<IReadOnlyDictionary<string, object?>>(), out Arg.Any<bool>()).Returns(_ => throw new InvalidOperationException(SecretValue));

        var invocation = await _invoker.InvokeAsync(skill, NoArguments, session, CancellationToken.None);

        invocation.Result.ErrorCode.ShouldBe(AssistantSkillErrors.InvalidParameter);
        invocation.PseudonymRefused.ShouldBeFalse();
        invocation.Details.ShouldBeEmpty();
        skill.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task Arguments_that_break_the_declared_parameters_give_invalid_parameter_with_parameter_names_only()
    {
        var skill = new FakeAssistantSkill(
            "sample_skill",
            _ => SkillResult.Ok(null),
            [new SkillParameter("take", "How many", SkillParameterType.Integer, true), new SkillParameter("words", "Words", SkillParameterType.String, true)]);

        var invocation = await _invoker.InvokeAsync(
            skill, new Dictionary<string, object?> { ["take"] = SecretValue }, new PassThroughPseudonymSession(), CancellationToken.None);

        invocation.Result.ErrorCode.ShouldBe(AssistantSkillErrors.InvalidParameter);
        invocation.Details.ShouldNotBeEmpty();
        string.Concat(invocation.Details).ShouldContain("take");
        string.Concat(invocation.Details).ShouldContain("words");
        string.Concat(invocation.Details).ShouldNotContain(SecretValue);
        skill.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task A_skill_that_throws_gives_skill_failed_and_no_message()
    {
        var skill = new FakeAssistantSkill("sample_skill", _ => throw new InvalidOperationException(SecretValue));

        var invocation = await _invoker.InvokeAsync(skill, NoArguments, new PassThroughPseudonymSession(), CancellationToken.None);

        invocation.Result.Success.ShouldBeFalse();
        invocation.Result.ErrorCode.ShouldBe(AssistantSkillErrors.SkillFailed);
        invocation.Details.ShouldBeEmpty();
        invocation.PseudonymRefused.ShouldBeFalse();
    }

    [Test]
    public async Task A_cancelled_call_propagates_the_cancellation_instead_of_a_failure()
    {
        using var source = new CancellationTokenSource();
        var skill = new FakeAssistantSkill("sample_skill", _ =>
        {
            source.Cancel();
            throw new OperationCanceledException(source.Token);
        });

        await Should.ThrowAsync<OperationCanceledException>(
            () => _invoker.InvokeAsync(skill, NoArguments, new PassThroughPseudonymSession(), source.Token));
    }

    private static IPseudonymSession SessionRestoringTo(IReadOnlyDictionary<string, object?> restored, bool refused)
    {
        var session = Substitute.For<IPseudonymSession>();
        session.RestoreValues(Arg.Any<IReadOnlyDictionary<string, object?>>(), out Arg.Any<bool>()).Returns(call =>
        {
            call[1] = refused;
            return restored;
        });
        return session;
    }
}
