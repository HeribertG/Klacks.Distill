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
public class StartMisskeyAuthorisationCommandHandlerTests
{
    private const string Host = "misskey.example";
    private const string NameMarker = "owner-name-marker-5a6b";

    private FakeMisskeyAuthorisation _authorisation = null!;
    private LogCapture _logs = null!;
    private StartMisskeyAuthorisationCommandHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _authorisation = new FakeMisskeyAuthorisation();
        _logs = new LogCapture();
        _handler = new StartMisskeyAuthorisationCommandHandler(_authorisation, new CapturingLogger<StartMisskeyAuthorisationCommandHandler>(_logs));
    }

    [TestCase("http://x.example")]
    [TestCase("localhost")]
    [TestCase("10.0.0.1")]
    [TestCase("x.example:8443")]
    [TestCase("x.example/misskey")]
    [TestCase("")]
    public async Task A_server_the_host_rule_refuses_is_not_contacted(string server)
    {
        var authorisation = Substitute.For<IMisskeyAuthorisation>();
        var handler = new StartMisskeyAuthorisationCommandHandler(authorisation, NullLogger<StartMisskeyAuthorisationCommandHandler>.Instance);

        var start = await handler.Handle(new StartMisskeyAuthorisationCommand(new MisskeyServerInput { Server = server }), CancellationToken.None);

        start.Result.ShouldBe(StartMisskeyAuthorisationResult.InvalidServer);
        authorisation.ReceivedCalls().ShouldBeEmpty();
    }

    [Test]
    public async Task A_valid_server_is_normalised_and_started_with_the_choices_of_the_owner()
    {
        var input = new MisskeyServerInput
        {
            Server = "  https://Misskey.Example/  ", DisplayName = "  Arbeit  ", ProcessingMode = SourceProcessingMode.NotifyOnly,
            NotifyPreviewEnabled = false, IconKey = "network-community",
        };

        var start = await _handler.Handle(new StartMisskeyAuthorisationCommand(input), CancellationToken.None);

        start.ShouldBeSameAs(_authorisation.StartResult);
        var call = _authorisation.Starts.Single();
        call.Host.ShouldBe(Host);
        call.Options.ShouldBe(new MisskeyAuthorisationOptions("Arbeit", SourceProcessingMode.NotifyOnly, false, "network-community"));
        call.RenewAccountId.ShouldBeNull();
    }

    [Test]
    public async Task The_defaults_are_distill_mode_and_a_preview()
    {
        await _handler.Handle(new StartMisskeyAuthorisationCommand(new MisskeyServerInput { Server = Host }), CancellationToken.None);

        var options = _authorisation.Starts.Single().Options;
        options.ProcessingMode.ShouldBe(SourceProcessingMode.Distill);
        options.NotifyPreviewEnabled.ShouldBeTrue();
        options.DisplayName.ShouldBeNull();
    }

    [Test]
    public async Task A_name_empty_after_cleaning_is_refused_first()
    {
        var input = new MisskeyServerInput { Server = "http://x.example", DisplayName = char.ConvertFromUtf32(0x202E) };

        var start = await _handler.Handle(new StartMisskeyAuthorisationCommand(input), CancellationToken.None);

        start.Result.ShouldBe(StartMisskeyAuthorisationResult.InvalidName);
        _authorisation.Starts.ShouldBeEmpty();
    }

    [TestCase(StartMisskeyAuthorisationResult.NotMisskey)]
    [TestCase(StartMisskeyAuthorisationResult.TooOld)]
    [TestCase(StartMisskeyAuthorisationResult.TooManyPending)]
    [TestCase(StartMisskeyAuthorisationResult.RateLimited)]
    [TestCase(StartMisskeyAuthorisationResult.ServerUnavailable)]
    public async Task Each_probe_result_maps_to_its_outcome(StartMisskeyAuthorisationResult result)
    {
        _authorisation.StartResult = new MisskeyAuthorisationStart(result, RetryAfterSeconds: 42);

        var start = await _handler.Handle(
            new StartMisskeyAuthorisationCommand(new MisskeyServerInput { Server = Host }), CancellationToken.None);

        start.Result.ShouldBe(result);
        start.RetryAfterSeconds.ShouldBe(42);
    }

    [Test]
    public async Task A_fourth_attempt_is_too_many_pending()
    {
        _authorisation.StartResult = new MisskeyAuthorisationStart(StartMisskeyAuthorisationResult.TooManyPending);

        var start = await _handler.Handle(
            new StartMisskeyAuthorisationCommand(new MisskeyServerInput { Server = Host }), CancellationToken.None);

        start.Result.ShouldBe(StartMisskeyAuthorisationResult.TooManyPending);
    }

    [Test]
    public async Task Log_lines_carry_no_server_name_or_address()
    {
        await _handler.Handle(
            new StartMisskeyAuthorisationCommand(new MisskeyServerInput { Server = Host, DisplayName = NameMarker }), CancellationToken.None);
        _authorisation.StartResult = new MisskeyAuthorisationStart(StartMisskeyAuthorisationResult.NotMisskey);
        await _handler.Handle(new StartMisskeyAuthorisationCommand(new MisskeyServerInput { Server = Host }), CancellationToken.None);
        await _handler.Handle(new StartMisskeyAuthorisationCommand(new MisskeyServerInput { Server = "http://x.example" }), CancellationToken.None);

        _logs.Entries.ShouldNotBeEmpty();
        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldNotContain(Host);
        logged.ShouldNotContain("x.example");
        logged.ShouldNotContain(NameMarker);
        logged.ShouldNotContain("miauth");
    }

    [Test]
    public void The_string_form_of_the_command_shows_nothing_of_the_input()
    {
        new StartMisskeyAuthorisationCommand(new MisskeyServerInput { Server = Host, DisplayName = NameMarker }).ToString()
            .ShouldNotContain(Host);
    }
}
