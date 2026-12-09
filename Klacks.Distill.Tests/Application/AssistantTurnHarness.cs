// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Assistant.Actions;
using Klacks.Distill.Api.Application.Assistant.Navigation;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using NSubstitute;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The pieces of an assistant turn with doubles at every edge (model, history, usage, clock, settings), put together the way the
/// application does, so a test only says what the model answers and which skills exist.
/// </summary>
internal sealed class AssistantTurnHarness
{
    internal const string ModelId = "test-model";
    internal const int DailyBudget = 1_000_000;

    private readonly IAssistantLlmResolver _resolver = Substitute.For<IAssistantLlmResolver>();
    private AssistantTurnService? _service;

    internal AssistantTurnHarness(ILLMProvider provider, IPseudonymSession? session = null, params IAssistantSkill[] skills)
    {
        Session = session ?? new PassThroughPseudonymSession();
        Provider = provider;
        Skills = skills;
        SetupRuns = new SetupPlaybookRunStore(Time);
        _resolver.ResolveAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult<AssistantLlm?>(new AssistantLlm(Provider, Session, ModelId)));
        SetupState.ReadLineAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<string?>(null));
        Settings.GetAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(new EffectiveDistillSettings("en", Budget, StartGreetingMode.Model)));
    }

    /// <summary>
    /// The installation the action skills and the confirmation path of the turn act on; set it before the first turn when the
    /// skills of the test were built on another one.
    /// </summary>
    internal ActionTestWorld Actions { get; init; } = new();

    /// <summary>
    /// The navigation state of the turn; set it before the first turn when a navigation skill of the test was built on another one.
    /// </summary>
    internal AssistantNavigationTurnState Navigation { get; init; } = new();

    internal ILLMProvider Provider { get; }

    internal IPseudonymSession Session { get; }

    internal IReadOnlyList<IAssistantSkill> Skills { get; }

    internal int Budget { get; set; } = DailyBudget;

    internal RecordingEventSink Sink { get; } = new();

    internal InMemoryAssistantHistory History { get; } = new();

    internal RecordingUsageRepository Usage { get; } = new();

    internal UsageRecordingBreaker Breaker { get; } = new();

    internal AssistantTurnGate Gate { get; } = new();

    internal IDistillSettingsProvider Settings { get; } = Substitute.For<IDistillSettingsProvider>();

    internal IAssistantSetupStateReader SetupState { get; } = Substitute.For<IAssistantSetupStateReader>();

    internal MovableClock Clock { get; } = new(new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc));

    internal ManualTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));

    internal LogCapture Logs { get; } = new();

    internal SetupPlaybookRunStore SetupRuns { get; }

    internal RecordingFallbackUses FallbackUses { get; } = new();

    internal AssistantTurnService Service => _service ??= Create();

    internal void NoModel() =>
        _resolver.ResolveAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<AssistantLlm?>(null));

    internal Task<AssistantErrorCode?> RunAsync(string? message, CancellationToken cancellationToken = default) =>
        Service.RunAsync(new AssistantTurnRequest(message), Sink, cancellationToken);

    internal Task<AssistantErrorCode?> AskSetupHelpAsync(Guid? confirmsPendingId = null, string message = "Help me with this step.") =>
        Service.RunAsync(new AssistantTurnRequest(message, confirmsPendingId, "en", SetupHelp: true), Sink, CancellationToken.None);

    internal Task<AssistantErrorCode?> RunAsync(string? message, Guid? confirmsPendingId, string language = "de") =>
        Service.RunAsync(new AssistantTurnRequest(message, confirmsPendingId, language), Sink, CancellationToken.None);

    private AssistantTurnService Create() => new(
        _resolver,
        History,
        new AssistantSkillCatalogue(Skills),
        Gate,
        Settings,
        Usage,
        Breaker,
        Clock,
        Time,
        new CapturingLogger<AssistantTurnService>(Logs),
        new AssistantTurnActionSteps(Actions.Store, Actions.Service(), Actions.Turn),
        Navigation,
        new SetupHelpTurns(SetupRuns, FallbackUses, Clock, new CapturingLogger<SetupHelpTurns>(Logs)),
        SetupState);
}
