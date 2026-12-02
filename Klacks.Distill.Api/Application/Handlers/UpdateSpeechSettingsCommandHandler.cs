// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Changes the speech settings. A sent address goes through <see cref="ProviderBaseUrlRule"/>, the rule of the LLM providers (https;
/// plain http to this machine only, so a key never travels in clear text to another host; no user info, query or fragment) and is
/// stored normalised; a blank address removes the stored one, an address left out (null) keeps it. The local engine needs an address
/// (sent or stored). The key is encrypted before it is stored; a key left out or blank keeps the stored key, the clear flag removes it
/// and wins over a key sent with it. A new address on another scheme, host or port drops the stored key unless a key comes with the
/// same request, so a key never travels to a host it was not entered for. Nothing is stored for a refused change. The time of the
/// change is the UTC system time, never the installation clock. The switch for spoken replies and the voice are kept when left out
/// (null); a voice outside <see cref="SpeechVoiceIds.All"/> is refused.
/// </summary>
/// <param name="repository">Reads and stores the single settings row</param>
/// <param name="protector">Encrypts the access key</param>
/// <param name="time">Names the time of the change</param>
public sealed class UpdateSpeechSettingsCommandHandler(ISpeechSettingsRepository repository, ISecretProtector protector, TimeProvider time)
    : IRequestHandler<UpdateSpeechSettingsCommand, UpdateSpeechSettingsResult>
{
    public async Task<UpdateSpeechSettingsResult> Handle(UpdateSpeechSettingsCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        var stored = await repository.FindAsync(cancellationToken);
        var addressSent = input.LocalSttUrl is not null;
        var addressCleared = addressSent && string.IsNullOrWhiteSpace(input.LocalSttUrl);

        var sentKey = string.IsNullOrWhiteSpace(input.ApiKey) ? null : input.ApiKey.Trim();
        var keyDropped = input.ClearApiKey;
        var newKeySent = !keyDropped && sentKey is not null;
        var normalized = addressSent && !addressCleared ? ProviderBaseUrlRule.Normalize(input.LocalSttUrl, requiresApiKey: true, newKeySent) : null;
        if (addressSent && !addressCleared && normalized is null)
        {
            return UpdateSpeechSettingsResult.InvalidAddress;
        }

        if (input.ReplyVoice is not null && !SpeechVoiceIds.All.Contains(input.ReplyVoice, StringComparer.Ordinal))
        {
            return UpdateSpeechSettingsResult.ReplyVoiceNotAllowed;
        }

        var resultingAddress = addressSent ? normalized : stored?.LocalSttUrl;
        var addressChanged = addressSent && !LlmProviderEndpointRule.IsSameEndpoint(stored?.LocalSttUrl, resultingAddress);
        if (input.Engine == SpeechEngine.LocalStt && resultingAddress is null)
        {
            return UpdateSpeechSettingsResult.AddressRequired;
        }

        var storedKeyStays = !keyDropped && !addressChanged && !string.IsNullOrEmpty(stored?.ProtectedApiKey);
        var resultingKey = newKeySent ? protector.Protect(sentKey!) : storedKeyStays ? stored!.ProtectedApiKey : null;
        await repository.SaveAsync(
            input.Engine!.Value,
            resultingAddress,
            resultingKey,
            input.SpokenReplies ?? stored?.SpokenReplies ?? true,
            input.ReplyVoice ?? stored?.ReplyVoice ?? SpeechVoiceIds.Default,
            time.GetUtcNow().UtcDateTime,
            cancellationToken);
        return UpdateSpeechSettingsResult.Updated;
    }
}
