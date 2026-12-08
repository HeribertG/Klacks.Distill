// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Services;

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
/// </summary>
public sealed partial class SpeechServiceOptions
{
    public const string SectionName = "Distill:Speech";

    public const string DefaultLocalSttUrl = "http://127.0.0.1:5095/";

    public const string InvalidAddressMessage =
        "Distill:Speech:LocalSttUrl must be an https address, or an http address of this machine or of the internal service host, without user info, query or fragment.";

    public string LocalSttUrl { get; set; } = DefaultLocalSttUrl;

    /// <summary>The key of the speech service; empty when the service needs none (the owner's own computer).</summary>
    public string? ApiKey { get; set; }

    public bool HasApiKey => !string.IsNullOrWhiteSpace(ApiKey);

    /// <summary>
    /// The one host of a container network that may be reached over plain http (for example <c>distill-stt</c>): a single DNS label,
    /// only together with <see cref="ApiKey"/>. Empty: only https or this machine.
    /// </summary>
    public string? InternalServiceHost { get; set; }

    /// <summary>
    /// The address in its normalised form (trailing slash); null when the endpoint rule refuses it and it is not the internal
    /// service host.
    /// </summary>
    public string? NormalizedLocalSttUrl =>
        ProviderBaseUrlRule.Normalize(LocalSttUrl, requiresApiKey: true, hasApiKey: false) ?? NormalizedInternalUrl();

    /// <summary>True when the host is the configured internal service host and a key is set.</summary>
    /// <param name="host">The host of a speech address</param>
    public bool IsInternalServiceHost(string host) =>
        HasApiKey
        && !string.IsNullOrWhiteSpace(InternalServiceHost)
        && InternalHostPattern().IsMatch(InternalServiceHost)
        && string.Equals(host, InternalServiceHost, StringComparison.OrdinalIgnoreCase);

    private string? NormalizedInternalUrl()
    {
        var trimmed = LocalSttUrl?.Trim();
        if (string.IsNullOrEmpty(trimmed)
            || trimmed.Contains(ProviderBaseUrlRule.QueryStart)
            || trimmed.Contains(ProviderBaseUrlRule.FragmentStart)
            || !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttp
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !IsInternalServiceHost(uri.DnsSafeHost))
        {
            return null;
        }

        return uri.AbsoluteUri.EndsWith(ProviderBaseUrlRule.PathSeparator)
            ? uri.AbsoluteUri
            : uri.AbsoluteUri + ProviderBaseUrlRule.PathSeparator;
    }

    [GeneratedRegex("^[a-z][a-z0-9-]{0,62}$", RegexOptions.CultureInvariant)]
    private static partial Regex InternalHostPattern();
}
