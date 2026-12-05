// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Headers;
using Klacks.Distill.Api.Application.Options;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Infrastructure.Speech;

/// <summary>
/// Adds the configured key of the speech service as <c>Authorization: Bearer</c> to every request of the speech client; without a
/// configured key the request leaves unchanged. The client only ever calls the configured address (redirects are not followed), so the
/// key never goes anywhere else.
/// </summary>
/// <param name="options">The section <c>Distill:Speech</c> with the optional key</param>
public sealed class LocalSttApiKeyHandler(IOptions<SpeechServiceOptions> options) : DelegatingHandler
{
    private const string BearerScheme = "Bearer";

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        AddKey(request);
        return base.SendAsync(request, cancellationToken);
    }

    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        AddKey(request);
        return base.Send(request, cancellationToken);
    }

    private void AddKey(HttpRequestMessage request)
    {
        var settings = options.Value;
        if (settings.HasApiKey)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(BearerScheme, settings.ApiKey!.Trim());
        }
    }
}
