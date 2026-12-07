// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Application.Assistant.Greeting;

/// <summary>
/// Tells whether the installation still lacks a first setup step: a default model comes first (it is chosen once and can never be
/// deleted, so a provider switched off later never brings the welcome back), then at least one connected source. Reads only existence,
/// never a name or a secret.
/// </summary>
/// <param name="llmSettings">Reads whether a default model was ever chosen</param>
/// <param name="sources">Lists the connected sources</param>
public sealed class StartGreetingFirstStepReader(ILlmSettingsRepository llmSettings, ISourceAccountRepository sources)
    : IStartGreetingFirstStepReader
{
    public async Task<StartGreetingFirstStep> ReadAsync(CancellationToken cancellationToken)
    {
        if (await llmSettings.FindDefaultModelAsync(cancellationToken) is null)
        {
            return StartGreetingFirstStep.ConnectAi;
        }

        return (await sources.ListAsync(cancellationToken)).Count == 0 ? StartGreetingFirstStep.ConnectSource : StartGreetingFirstStep.None;
    }
}
