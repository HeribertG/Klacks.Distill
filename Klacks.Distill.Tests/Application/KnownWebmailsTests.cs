// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// Every webmail entry is an https start page on an allow-listed host and belongs to a provider of the IMAP table with the same domain
/// and server, so a webmail link is never offered for a server Distill does not know (decision D16).
/// </summary>
[TestFixture]
public class KnownWebmailsTests
{
    [Test]
    public void Every_entry_is_an_https_start_page_of_a_known_provider()
    {
        KnownWebmails.All.ShouldNotBeEmpty();
        foreach (var entry in KnownWebmails.All)
        {
            var uri = new Uri(entry.Url);
            uri.Scheme.ShouldBe(Uri.UriSchemeHttps);
            uri.Query.ShouldBeEmpty();
            uri.Fragment.ShouldBeEmpty();
            uri.UserInfo.ShouldBeEmpty();
            if (entry.Domain is not null)
            {
                KnownMailProviders.All.ShouldContain(provider => provider.Domains.Contains(entry.Domain) && provider.ImapHost == entry.ImapHost);
            }
        }
    }

    [Test]
    public void Every_entry_is_on_an_allow_listed_host()
    {
        foreach (var entry in KnownWebmails.All)
        {
            MailOpenLinkAllowList.IsAllowed(entry.Url).ShouldBeTrue(entry.Domain ?? entry.ImapHost);
        }
    }

    [Test]
    public void Each_domain_has_one_entry()
    {
        KnownWebmails.All.Where(entry => entry.Domain is not null).Select(entry => entry.Domain).ShouldBeUnique();
    }

    [Test]
    public void An_entry_without_a_domain_is_the_only_entry_of_its_imap_server()
    {
        foreach (var entry in KnownWebmails.All.Where(entry => entry.Domain is null))
        {
            KnownWebmails.All.Count(other => other.ImapHost == entry.ImapHost).ShouldBe(1, entry.ImapHost);
        }
    }
}
