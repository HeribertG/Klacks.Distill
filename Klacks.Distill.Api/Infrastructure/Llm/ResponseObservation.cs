// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace Klacks.Distill.Api.Infrastructure.Llm;

/// <summary>
/// What <see cref="ResponseObservingHandler"/> saw of the last request of one model test: its status, or the type of the failure that
/// ended it (<see cref="Blocked"/>: the connect guard refused the destination because its address is private and not approved). A provider client turns a failed answer into text that may carry the provider's own words, so the test is classified
/// from this instead.
/// </summary>
public sealed class ResponseObservation
{
    public HttpStatusCode? StatusCode { get; set; }

    public bool Failed { get; set; }

    public bool Cancelled { get; set; }

    public bool Blocked { get; set; }
}
