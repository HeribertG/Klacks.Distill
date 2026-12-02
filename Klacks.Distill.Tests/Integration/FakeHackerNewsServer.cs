// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.RegularExpressions;
using Klacks.Distill.Tests.Infrastructure;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The Hacker News API in memory on top of <see cref="FakeHackerNewsHttpHandler"/>: one user with his submitted ids and the items
/// added to it. It answers only a GET of the two templates (<c>v0/user/&lt;name&gt;.json</c>, <c>v0/item/&lt;id&gt;.json</c>) on the
/// fixed host and throws on any other method, host or path, recording it in <see cref="Violations"/>. Nothing leaves the process.
/// </summary>
internal sealed partial class FakeHackerNewsServer : IDisposable
{
    private readonly List<long> _submitted = [];
    private readonly List<FakeMastodonRequest> _violations = [];
    private readonly string _userName;

    internal FakeHackerNewsServer(string userName)
    {
        _userName = userName;
        Handler = new FakeHackerNewsHttpHandler { BeforeAnswer = CheckAsync };
        PublishUser();
    }

    internal FakeHackerNewsHttpHandler Handler { get; }

    internal Action<FakeMastodonRequest>? DuringRequest { get; set; }

    internal IReadOnlyList<FakeMastodonRequest> Violations => [.. _violations];

    internal static string Text(long id) => id.ToString(CultureInfo.InvariantCulture);

    internal void AddOwn(long id, string json)
    {
        if (!_submitted.Contains(id))
        {
            _submitted.Insert(0, id);
        }

        Handler.SetItem(Text(id), json);
        PublishUser();
    }

    internal void AddItem(long id, string json) => Handler.SetItem(Text(id), json);

    internal void RemoveUser() => Handler.Answer(FakeHackerNewsHttpHandler.UserPath(_userName), FakeMastodonAnswer.Json("null"));

    public void Dispose() => Handler.Dispose();

    [GeneratedRegex(@"\Av0/(user/[A-Za-z0-9_-]+|item/[1-9][0-9]*)\.json\z", RegexOptions.CultureInvariant)]
    private static partial Regex Template();

    private void PublishUser() => Handler.SetUser(_userName, HackerNewsTestJson.User(_userName, [.. _submitted]));

    private Task CheckAsync(FakeMastodonRequest request, CancellationToken cancellationToken)
    {
        if (request.HttpMethod != HttpMethod.Get
            || !string.Equals(request.Uri.Host, FakeHackerNewsHttpHandler.ApiHost, StringComparison.Ordinal)
            || !string.Equals(request.Uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)
            || request.Uri.Query.Length > 0
            || !Template().IsMatch(request.Path))
        {
            lock (_violations)
            {
                _violations.Add(request);
            }

            throw new InvalidOperationException("The fake Hacker News server refuses this request.");
        }

        DuringRequest?.Invoke(request);
        return Task.CompletedTask;
    }
}
