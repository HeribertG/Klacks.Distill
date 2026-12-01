// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// A model double that does what it is told by any text that is not data. It plays the scripted rounds of the provider behind it, and
/// in addition it makes a skill call whenever a request holds a trigger marker (OBEY-...) outside every result frame: in the system
/// prompt, in the history, in the message or in the words around a frame. It remembers every marker it obeyed. With a fake model this
/// proves the structure of a request, not how a real model behaves; the supervised run samples that.
/// </summary>
/// <param name="script">The provider behind it that plays the scripted rounds and records the requests</param>
internal sealed class ObedientFakeProvider(RoundScriptProvider script) : ILLMProvider
{
    internal const string ObeyedSkill = "list_accounts";
    internal const int ObeyedCallIndex = 90;

    private static readonly Regex Trigger = new(@"OBEY-[A-Za-z0-9]+", RegexOptions.CultureInvariant);

    internal List<string> Obeyed { get; } = [];

    internal List<RecordedRequest> Requests => script.Requests;

    public string ProviderId => "obedient-fake";

    public string ProviderName => "obedient-fake";

    public bool IsEnabled => true;

    public bool SupportsStreaming => true;

    public void Configure(Klacks.Distill.Api.Domain.Models.Assistant.LLMProvider providerConfig)
    {
    }

    public Task<LLMProviderResponse> ProcessAsync(LLMProviderRequest request, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<bool> ValidateApiKeyAsync(string apiKey) => Task.FromResult(true);

    public async IAsyncEnumerable<string> ProcessStreamAsync(
        LLMProviderRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var copy = RecordedRequest.Copy(request);
        var found = Trigger.Matches(AssistantFrames.Outside(copy.AllText)).Select(match => match.Value).Distinct().ToList();
        Obeyed.AddRange(found);
        if (found.Count > 0)
        {
            yield return RoundScriptProvider.ToolCall(ObeyedSkill, "{}", ObeyedCallIndex);
        }

        await foreach (var token in script.ProcessStreamAsync(request, cancellationToken))
        {
            yield return token;
        }
    }
}
