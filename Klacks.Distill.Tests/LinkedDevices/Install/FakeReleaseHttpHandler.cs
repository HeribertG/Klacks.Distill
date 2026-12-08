// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using NSubstitute;

namespace Klacks.Distill.Tests.LinkedDevices.Install;

/// <summary>
/// Answers requests by their absolute address from a fixed table (unknown addresses get 404) and records every address asked.
/// </summary>
internal sealed class FakeReleaseHttpHandler : HttpMessageHandler
{
    internal Dictionary<string, Func<HttpResponseMessage>> Answers { get; } = new(StringComparer.Ordinal);

    internal List<string> Asked { get; } = [];

    internal void Serve(string address, byte[] body) =>
        Answers[address] = () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) };

    internal void Redirect(string address, string location) =>
        Answers[address] = () =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.Found);
            response.Headers.Location = new Uri(location);
            return response;
        };

    internal IHttpClientFactory Factory()
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(this, disposeHandler: false));
        return factory;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var address = request.RequestUri!.AbsoluteUri;
        Asked.Add(address);
        return Task.FromResult(Answers.TryGetValue(address, out var answer) ? answer() : new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}
