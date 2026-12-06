// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Presentation.Security;
using Microsoft.AspNetCore.Http;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The session state the assistant's executor reads fails closed: without a request, or with a request that carries no validated
/// session, the session counts as restricted to the recovery way.
/// </summary>
[TestFixture]
public class HttpOwnerSessionStateTests
{
    [Test]
    public void Without_a_request_the_session_counts_as_restricted()
    {
        var state = new HttpOwnerSessionState(new HttpContextAccessor { HttpContext = null });

        state.RecoveryRestricted.ShouldBeTrue();
    }

    [Test]
    public void A_request_without_a_validated_session_counts_as_restricted()
    {
        var state = new HttpOwnerSessionState(new HttpContextAccessor { HttpContext = new DefaultHttpContext() });

        state.RecoveryRestricted.ShouldBeTrue();
    }
}
