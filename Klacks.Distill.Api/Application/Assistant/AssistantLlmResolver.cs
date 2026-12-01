// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

namespace Klacks.Distill.Api.Application.Assistant;

/// <summary>
/// The only class of the assistant that asks the factory for the default model, so the way a call is masked is decided in one place.
/// No usable default model gives null. With the switch on and a model that is not local, the provider is wrapped in the restoring
/// decorator and a masking session with a fresh dictionary is made. With the switch off, or when the base URL of the model is local
/// (loopback, private network, container name: nothing leaves the house, owner decision Q3), the plain provider and the pass-through
/// session are used and the dictionary is not read. A dictionary that cannot be built stops the turn before any provider is touched.
/// The mail pipeline does not come through here and is not changed.
/// </summary>
/// <param name="factory">Builds the provider of the default model</param>
/// <param name="settings">Tells whether the owner switched the masking on</param>
/// <param name="dictionarySource">Builds the masking dictionary of the turn</param>
public sealed class AssistantLlmResolver(
    ILlmProviderFactory factory, IDistillSettingsProvider settings, IPseudonymDictionarySource dictionarySource) : IAssistantLlmResolver
{
    public async Task<AssistantLlm?> ResolveAsync(CancellationToken cancellationToken)
    {
        var configured = await factory.ResolveDefaultAsync(cancellationToken);
        if (configured is null)
        {
            return null;
        }

        var effective = await settings.GetAsync(cancellationToken);
        if (!effective.AssistantPseudonymize || LocalModelEndpoint.IsLocal(configured.LocalCandidateBaseUrl, configured.ApiModelId))
        {
            return new AssistantLlm(configured.Provider, new PassThroughPseudonymSession(), configured.ApiModelId);
        }

        var dictionary = await dictionarySource.BuildAsync(cancellationToken);
        var session = new PseudonymSession(dictionary);
        return new AssistantLlm(new PseudonymizingLlmProvider(configured.Provider, session), session, configured.ApiModelId);
    }
}
