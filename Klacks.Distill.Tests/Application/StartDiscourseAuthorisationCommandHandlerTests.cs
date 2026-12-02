// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class StartDiscourseAuthorisationCommandHandlerTests
{
    private const string Host = "forum.example";
    private const string NameMarker = "owner-name-marker-5a6b";

    private FakeDiscourseAuthorisation _authorisation = null!;
    private LogCapture _logs = null!;
    private StartDiscourseAuthorisationCommandHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _authorisation = new FakeDiscourseAuthorisation();
        _logs = new LogCapture();
        _handler = new StartDiscourseAuthorisationCommandHandler(_authorisation, new CapturingLogger<StartDiscourseAuthorisationCommandHandler>(_logs));
    }

    [TestCase("http://x.example")]
    [TestCase("localhost")]
    [TestCase("10.0.0.1")]
    [TestCase("x.example:8443")]
    [TestCase("x.example/forum")]
    [TestCase("")]
    public async Task A_forum_the_host_rule_refuses_is_not_contacted(string forum)
    {
        var authorisation = Substitute.For<IDiscourseAuthorisation>();
        var handler = new StartDiscourseAuthorisationCommandHandler(authorisation, NullLogger<StartDiscourseAuthorisationCommandHandler>.Instance);

        var start = await handler.Handle(new StartDiscourseAuthorisationCommand(new DiscourseForumInput { Forum = forum }), CancellationToken.None);

        start.Result.ShouldBe(StartDiscourseAuthorisationResult.InvalidForum);
        authorisation.ReceivedCalls().ShouldBeEmpty();
    }

    [Test]
    public async Task A_valid_forum_is_normalised_and_started_with_the_choices_of_the_owner()
    {
        var input = new DiscourseForumInput
        {
            Forum = "  https://Forum.Example/  ", DisplayName = "  Arbeit  ", ProcessingMode = SourceProcessingMode.NotifyOnly,
            NotifyPreviewEnabled = false, IconKey = "network-forum",
        };

        var start = await _handler.Handle(new StartDiscourseAuthorisationCommand(input), CancellationToken.None);

        start.ShouldBeSameAs(_authorisation.StartResult);
        var call = _authorisation.Starts.Single();
        call.Host.ShouldBe(Host);
        call.Options.ShouldBe(new DiscourseAuthorisationOptions("Arbeit", SourceProcessingMode.NotifyOnly, false, "network-forum"));
        call.RenewAccountId.ShouldBeNull();
        call.ClientId.ShouldBeNull();
    }

    [Test]
    public async Task The_defaults_are_distill_mode_and_a_preview()
    {
        await _handler.Handle(new StartDiscourseAuthorisationCommand(new DiscourseForumInput { Forum = Host }), CancellationToken.None);

        var options = _authorisation.Starts.Single().Options;
        options.ProcessingMode.ShouldBe(SourceProcessingMode.Distill);
        options.NotifyPreviewEnabled.ShouldBeTrue();
        options.DisplayName.ShouldBeNull();
    }

    [Test]
    public async Task A_name_empty_after_cleaning_is_refused_first()
    {
        var input = new DiscourseForumInput { Forum = "http://x.example", DisplayName = char.ConvertFromUtf32(0x202E) };

        var start = await _handler.Handle(new StartDiscourseAuthorisationCommand(input), CancellationToken.None);

        start.Result.ShouldBe(StartDiscourseAuthorisationResult.InvalidName);
        _authorisation.Starts.ShouldBeEmpty();
    }

    [TestCase(StartDiscourseAuthorisationResult.NotDiscourse)]
    [TestCase(StartDiscourseAuthorisationResult.NoDeviceCode)]
    [TestCase(StartDiscourseAuthorisationResult.ScopeNotAllowed)]
    [TestCase(StartDiscourseAuthorisationResult.TooManyPending)]
    [TestCase(StartDiscourseAuthorisationResult.RateLimited)]
    [TestCase(StartDiscourseAuthorisationResult.ServerUnavailable)]
    public async Task Each_result_of_the_authorisation_is_handed_on(StartDiscourseAuthorisationResult result)
    {
        _authorisation.StartResult = new DiscourseAuthorisationStart(result, RetryAfterSeconds: 42);

        var start = await _handler.Handle(
            new StartDiscourseAuthorisationCommand(new DiscourseForumInput { Forum = Host }), CancellationToken.None);

        start.Result.ShouldBe(result);
        start.RetryAfterSeconds.ShouldBe(42);
    }

    [Test]
    public async Task Log_lines_carry_no_forum_name_or_code()
    {
        await _handler.Handle(
            new StartDiscourseAuthorisationCommand(new DiscourseForumInput { Forum = Host, DisplayName = NameMarker }), CancellationToken.None);
        await _handler.Handle(new StartDiscourseAuthorisationCommand(new DiscourseForumInput { Forum = "http://x.example" }), CancellationToken.None);

        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldNotContain(Host);
        logged.ShouldNotContain("x.example");
        logged.ShouldNotContain(NameMarker);
        logged.ShouldNotContain("ABCD-2345");
    }

    [Test]
    public void The_string_form_of_the_command_shows_nothing_of_the_input()
    {
        new StartDiscourseAuthorisationCommand(new DiscourseForumInput { Forum = Host, DisplayName = NameMarker }).ToString()
            .ShouldNotContain(Host);
    }
}
