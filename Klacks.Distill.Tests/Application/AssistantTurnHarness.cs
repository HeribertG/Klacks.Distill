// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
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

    internal AssistantTurnHarness(ILLMProvider provider, IPseudonymSession? session = null, params IAssistantSkill[] skills)
    {
        Session = session ?? new PassThroughPseudonymSession();
        Provider = provider;
        Skills = skills;
        _resolver.ResolveAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult<AssistantLlm?>(new AssistantLlm(Provider, Session, ModelId)));
        Settings.GetAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(new EffectiveDistillSettings("en", Budget)));
        Service = Create();
    }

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

    internal MovableClock Clock { get; } = new(new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc));

    internal ManualTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));

    internal LogCapture Logs { get; } = new();

    internal AssistantTurnService Service { get; }

    internal void NoModel() =>
        _resolver.ResolveAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<AssistantLlm?>(null));

    internal Task<AssistantErrorCode?> RunAsync(string? message, CancellationToken cancellationToken = default) =>
        Service.RunAsync(new AssistantTurnRequest(message), Sink, cancellationToken);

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
        new CapturingLogger<AssistantTurnService>(Logs));
}
