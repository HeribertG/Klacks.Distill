// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;

namespace Klacks.Distill.Api.Application.Options;

/// <summary>
/// The section <c>Distill:Speech</c>: where the local speech service (Klacks.Stt) listens. The owner never enters it; the start
/// script hands the address it starts Klacks.Stt at to the API (environment <c>Distill__Speech__LocalSttUrl</c>), and without it the
/// default is that same address. The value must pass <see cref="ProviderBaseUrlRule"/> as an endpoint without a key (https anywhere;
/// plain http to this machine only; no user info, query or fragment), which is checked when the API starts, so audio and spoken text
/// can never go to any other address. On a server the speech service runs with its own key (<c>Stt__ApiKey</c>); the same key is set
/// here (<c>Distill__Speech__ApiKey</c>) and sent as a bearer token with every call, and only to the configured address. The key is
/// never logged and never shown.
/// </summary>
public sealed class SpeechServiceOptions
{
    public const string SectionName = "Distill:Speech";

    public const string DefaultLocalSttUrl = "http://127.0.0.1:5095/";

    public const string InvalidAddressMessage =
        "Distill:Speech:LocalSttUrl must be an https address, or an http address of this machine, without user info, query or fragment.";

    public string LocalSttUrl { get; set; } = DefaultLocalSttUrl;

    /// <summary>The key of the speech service; empty when the service needs none (the owner's own computer).</summary>
    public string? ApiKey { get; set; }

    public bool HasApiKey => !string.IsNullOrWhiteSpace(ApiKey);

    /// <summary>
    /// The address in its normalised form (trailing slash); null when the endpoint rule refuses it.
    /// </summary>
    public string? NormalizedLocalSttUrl => ProviderBaseUrlRule.Normalize(LocalSttUrl, requiresApiKey: true, hasApiKey: false);
}
