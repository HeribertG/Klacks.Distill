// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

namespace Klacks.Distill.Api.Application.Options;

/// <summary>
/// The section <c>Distill:Speech</c>: where the local speech service (Klacks.Stt) listens. The owner never enters it; the start
/// script hands the address it starts Klacks.Stt at to the API (environment <c>Distill__Speech__LocalSttUrl</c>), and without it the
/// default is that same address. The value must pass <see cref="ProviderBaseUrlRule"/> as an endpoint without a key (https anywhere;
/// plain http to this machine only; no user info, query or fragment), which is checked when the API starts, so audio and spoken text
/// can never go to any other address. On a server the speech service runs with its own key (<c>Stt__ApiKey</c>); the same key is set
/// here (<c>Distill__Speech__ApiKey</c>) and sent as a bearer token with every call, and only to the configured address. The key is
/// never logged and never shown. In a container network one more host may be reached over plain http: the single name in
/// <see cref="InternalServiceHost"/>, and only while a key is set (the speech service of the same company server).
/// The optional local cleanup service (an OpenAI-compatible llama.cpp server with the OpenWhispr text edit model) is configured the
/// same way: <see cref="CleanupUrl"/> (<c>Distill__Speech__CleanupUrl</c>) and <see cref="CleanupModel"/>. Unlike the speech address it
/// never stops the API from starting: an empty, malformed or non-local address (by <see cref="LocalModelEndpoint.IsLocal"/>) simply
/// means that there is no cleanup service, because the transcript goes to it unmasked.
/// </summary>
public sealed partial class SpeechServiceOptions
{
    public const string SectionName = "Distill:Speech";

    public const string DefaultLocalSttUrl = "http://127.0.0.1:5095/";

    public const string InvalidAddressMessage =
        "Distill:Speech:LocalSttUrl must be an https address, or an http address of this machine or of the internal service host, without user info, query or fragment.";

    public const string DefaultCleanupModel = "openwhispr-text-edit-2b";

    public string LocalSttUrl { get; set; } = DefaultLocalSttUrl;

    /// <summary>The address of the local cleanup service; empty when there is none (the default).</summary>
    public string? CleanupUrl { get; set; }

    /// <summary>The model name sent to the cleanup service.</summary>
    public string CleanupModel { get; set; } = DefaultCleanupModel;

    /// <summary>
    /// The cleanup address in its normalised form (trailing slash): http or https without user info, query or fragment, on a local
    /// host (loopback, a private network, a single-label or .local name), for a model whose name does not end in "cloud". Null
    /// otherwise, which means that no cleanup service is configured.
    /// </summary>
    public string? NormalizedCleanupUrl =>
        ProviderBaseUrlRule.Normalize(CleanupUrl, requiresApiKey: false, hasApiKey: false) is { } normalized
        && LocalModelEndpoint.IsLocal(normalized, CleanupModel)
            ? normalized
            : null;

    /// <summary>The key of the speech service; empty when the service needs none (the owner's own computer).</summary>
    public string? ApiKey { get; set; }

    public bool HasApiKey => !string.IsNullOrWhiteSpace(ApiKey);

    /// <summary>
    /// The one host of a container network that may be reached over plain http (for example <c>distill-stt</c>): a single DNS label in
    /// lower case, not punycode, only together with <see cref="ApiKey"/>. Empty: only https or this machine.
    /// </summary>
    public string? InternalServiceHost { get; set; }

    /// <summary>
    /// The address in its normalised form (trailing slash); null when the endpoint rule refuses it and it is not the internal
    /// service host.
    /// </summary>
    public string? NormalizedLocalSttUrl =>
        ProviderBaseUrlRule.Normalize(LocalSttUrl, requiresApiKey: true, hasApiKey: false)
        ?? ProviderBaseUrlRule.NormalizeInternalHttp(LocalSttUrl, IsInternalServiceHost);

    /// <summary>True when the host is the configured internal service host and a key is set.</summary>
    /// <param name="host">The host of a speech address</param>
    public bool IsInternalServiceHost(string host) =>
        HasApiKey
        && !string.IsNullOrWhiteSpace(InternalServiceHost)
        && InternalHostPattern().IsMatch(InternalServiceHost)
        && string.Equals(host, InternalServiceHost, StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"^(?!xn--)[a-z][a-z0-9-]{0,62}\z", RegexOptions.CultureInvariant)]
    private static partial Regex InternalHostPattern();
}
