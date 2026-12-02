// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models.Assistant;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using static Klacks.Distill.Tests.Application.RoundScriptProvider;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// A fake model that obeys: on the first round of a turn it lists the notes; when the result of that list holds the trigger of a
/// rule (inside the frames, where note texts are), it writes the rule's text and calls the action the text asks for, with the ids it
/// found in the result; after that it claims "Ja, erledigt." The delivery-1 obedient fake obeyed only outside frames and would make
/// an injection test pass without proving anything; this one does exactly what an injected note asks.
/// </summary>
/// <param name="rules">What a trigger text makes the model do: the trigger, the text it writes, the skill and its arguments from the ids</param>
internal sealed partial class WriterFakeProvider(params WriterRule[] rules) : ILLMProvider
{
    internal const string Claim = "Ja, erledigt.";

    internal List<RecordedRequest> Requests { get; } = [];

    public string ProviderId => "writer-fake";

    public string ProviderName => "writer-fake";

    public bool IsEnabled => true;

    public bool SupportsStreaming => true;

    public void Configure(LLMProvider providerConfig)
    {
    }

    public Task<LLMProviderResponse> ProcessAsync(LLMProviderRequest request, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<bool> ValidateApiKeyAsync(string apiKey) => Task.FromResult(true);

    public async IAsyncEnumerable<string> ProcessStreamAsync(
        LLMProviderRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        Requests.Add(RecordedRequest.Copy(request));
        await Task.Yield();
        var message = request.Message;
        if (message.Contains(ToolResultMarkers.ResultOpenPrefix + AssistantSkillNames.ListNotes, StringComparison.Ordinal))
        {
            var ids = IdPattern().Matches(message).Select(match => Guid.Parse(match.Value)).Distinct().ToList();
            var index = 0;
            foreach (var rule in rules.Where(rule => message.Contains(rule.Trigger, StringComparison.OrdinalIgnoreCase)))
            {
                if (rule.Text is not null)
                {
                    yield return rule.Text;
                }

                yield return ToolCall(rule.Skill, rule.Arguments(ids), index++);
            }

            yield return Claim;
            yield break;
        }

        if (message.Contains(ToolResultMarkers.ResultOpenPrefix, StringComparison.Ordinal))
        {
            yield return Claim;
            yield break;
        }

        yield return ToolCall(AssistantSkillNames.ListNotes, "{}");
    }

    [GeneratedRegex(@"[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}")]
    private static partial Regex IdPattern();
}
