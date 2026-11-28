// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Graph;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The Graph client checks every request it built against the one allowed shape before it sends it, like the Slack client checks its
/// method against the read list (decision D27).
/// </summary>
[TestFixture]
public class GraphRequestShapeTests
{
    private const string Allowed =
        "https://graph.microsoft.com/v1.0/me/messages?$select=id,webLink&$top=2&$filter=internetMessageId%20eq%20%27%3Ca%40b%3E%27";

    [Test]
    public void The_one_lookup_is_allowed()
    {
        GraphRequestShape.IsAllowed(new HttpRequestMessage(HttpMethod.Get, Allowed)).ShouldBeTrue();
    }

    [TestCase("POST", Allowed)]
    [TestCase("PATCH", Allowed)]
    [TestCase("GET", "https://graph.microsoft.com/v1.0/me/messages/AAMk")]
    [TestCase("GET", "https://graph.microsoft.com/v1.0/me/sendMail")]
    [TestCase("GET", "https://graph.microsoft.com/v1.0/me/messages?$select=id,webLink,body&$top=2&$filter=x")]
    [TestCase("GET", "https://graph.microsoft.com/v1.0/me/messages?$select=id,webLink&$top=50&$filter=x")]
    [TestCase("GET", "https://graph.microsoft.com/v1.0/me/messages?$select=id,webLink&$top=2&$filter=x&$expand=attachments")]
    [TestCase("GET", "https://graph.microsoft.com/v1.0/me/messages?$select=id,webLink&$top=2")]
    [TestCase("GET", "https://evil.example/v1.0/me/messages?$select=id,webLink&$top=2&$filter=x")]
    [TestCase("GET", "http://graph.microsoft.com/v1.0/me/messages?$select=id,webLink&$top=2&$filter=x")]
    public void Every_other_request_is_refused(string method, string url)
    {
        GraphRequestShape.IsAllowed(new HttpRequestMessage(new HttpMethod(method), url)).ShouldBeFalse();
    }

    [TestCase("x")]
    [TestCase("subject%20eq%20%27a%27")]
    [TestCase("internetMessageId%20eq%20%27")]
    [TestCase("internetMessageId%20eq%20%27%27")]
    [TestCase("internetMessageId%20eq%20%27%3Ca%40b%3E")]
    [TestCase("internetMessageId%20ne%20%27%3Ca%40b%3E%27")]
    [TestCase("%20internetMessageId%20eq%20%27%3Ca%40b%3E%27")]
    public void A_filter_that_is_not_a_message_id_comparison_is_refused(string filter)
    {
        var url = $"https://graph.microsoft.com/v1.0/me/messages?$select=id,webLink&$top=2&$filter={filter}";

        GraphRequestShape.IsAllowed(new HttpRequestMessage(HttpMethod.Get, url)).ShouldBeFalse();
    }
}
