// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A <see cref="FakeDistiller"/> that runs a step of the test once, right before its first model call, to change the settings while a
/// pass is running.
/// </summary>
/// <param name="inner">Produces the notes</param>
/// <param name="beforeFirstCall">The step that runs once</param>
internal sealed class HookedDistiller(FakeDistiller inner, Func<Task> beforeFirstCall) : IMessageDistiller
{
    private bool _ran;

    public async Task<DistillOutcome> DistillAsync(
        ConfiguredLlm llm, SourceAccount account, MessageRef messageRef, SourceMessage message, string noteLanguage,
        bool briefingSentence, IReadOnlySet<string> aiExcludedExternalIds, CancellationToken cancellationToken)
    {
        if (!_ran)
        {
            _ran = true;
            await beforeFirstCall();
        }

        return await inner.DistillAsync(llm, account, messageRef, message, noteLanguage, briefingSentence, aiExcludedExternalIds, cancellationToken);
    }
}
