// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mail;
using MimeKit;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class BulkMailDetectorTests
{
    [TestCase("List-Unsubscribe", "<mailto:leave@list.test>", true)]
    [TestCase("List-Id", "<news.list.test>", true)]
    [TestCase("Precedence", "bulk", true)]
    [TestCase("Auto-Submitted", "auto-replied", true)]
    [TestCase("Auto-Submitted", "no", false)]
    [TestCase("X-Mailer", "Thunderbird", false)]
    public void Headers_decide_whether_a_mail_is_bulk(string header, string value, bool expected)
    {
        var headers = new HeaderList { { header, value } };

        BulkMailDetector.IsBulk(headers).ShouldBe(expected);
    }
}
