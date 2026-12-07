// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// A relying party for handler tests: writes fixed options and refuses every answer.
/// </summary>
internal sealed class RefusingRelyingParty : IPasskeyRelyingParty
{
    private const string Options = "{}";

    public string CreateRegistrationOptions(IReadOnlyList<byte[]> existingCredentialIds) => Options;

    public string CreateAssertionOptions(IReadOnlyList<byte[]> allowedCredentialIds) => Options;

    public Task<VerifiedPasskeyRegistration?> VerifyRegistrationAsync(string optionsJson, JsonElement credential, CancellationToken cancellationToken) =>
        Task.FromResult<VerifiedPasskeyRegistration?>(null);

    public byte[]? ReadCredentialId(JsonElement assertion) => null;

    public Task<long?> VerifyAssertionAsync(string optionsJson, JsonElement assertion, OwnerPasskey passkey, CancellationToken cancellationToken) =>
        Task.FromResult<long?>(null);
}
