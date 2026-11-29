// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// Every fact of the service table carries a source and a date no older than twelve months (design D10): a DMARC policy or a sender
/// address is a dated copy, and this test makes a review re-check it instead of trusting it forever. It fails on purpose when a date
/// gets old; the fix is to check the fact again and update the date and source, never to widen the window.
/// </summary>
[TestFixture]
public class KnownServicesGuardTests
{
    private const int MaxFactAgeMonths = 12;

    [Test]
    public void Every_service_fact_has_a_source_and_a_fresh_date()
    {
        var oldest = DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime).AddMonths(-MaxFactAgeMonths);

        KnownServices.All.ShouldNotBeEmpty();
        foreach (var service in KnownServices.All)
        {
            service.ProvingDomains.ShouldNotBeEmpty();
            service.NotificationSendersSource.ShouldNotBeNullOrWhiteSpace();
            service.NotificationSendersCheckedOn.ShouldBeGreaterThanOrEqualTo(oldest);
            foreach (var policy in service.EnforcingPolicies)
            {
                policy.Source.ShouldNotBeNullOrWhiteSpace();
                policy.CheckedOn.ShouldBeGreaterThanOrEqualTo(oldest);
                ServiceDomainRule.Belongs(policy.Domain, service.ProvingDomains).ShouldBeTrue();
            }
        }
    }

    [Test]
    public void Keys_are_short_lower_case_ascii_and_unique()
    {
        KnownServices.All.Select(service => service.Key).ShouldBeUnique();
        KnownServices.All.ShouldAllBe(service =>
            service.Key.Length <= Klacks.Distill.Api.Domain.Constants.FieldLimits.ServiceKeyLength
            && service.Key.All(character => character >= 'a' && character <= 'z'));
    }
}
