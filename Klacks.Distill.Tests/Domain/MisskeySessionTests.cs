// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class MisskeySessionTests
{
    [Test]
    public void A_lowercase_uuid_v4_is_a_session()
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            MisskeySession.IsSession(Guid.NewGuid().ToString()).ShouldBeTrue();
        }

        MisskeySession.IsSession("0b9c1e3a-5d6f-4a7b-8c9d-0e1f2a3b4c5d").ShouldBeTrue();
        MisskeySession.IsSession("0b9c1e3a-5d6f-4a7b-9c9d-0e1f2a3b4c5d").ShouldBeTrue();
        MisskeySession.IsSession("0b9c1e3a-5d6f-4a7b-ac9d-0e1f2a3b4c5d").ShouldBeTrue();
        MisskeySession.IsSession("0b9c1e3a-5d6f-4a7b-bc9d-0e1f2a3b4c5d").ShouldBeTrue();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("0B9C1E3A-5D6F-4A7B-8C9D-0E1F2A3B4C5D")]
    [TestCase("0b9c1e3a5d6f4a7b8c9d0e1f2a3b4c5d")]
    [TestCase("{0b9c1e3a-5d6f-4a7b-8c9d-0e1f2a3b4c5d}")]
    [TestCase("0b9c1e3a-5d6f-1a7b-8c9d-0e1f2a3b4c5d")]
    [TestCase("0b9c1e3a-5d6f-5a7b-8c9d-0e1f2a3b4c5d")]
    [TestCase("0b9c1e3a-5d6f-4a7b-7c9d-0e1f2a3b4c5d")]
    [TestCase("0b9c1e3a-5d6f-4a7b-cc9d-0e1f2a3b4c5d")]
    [TestCase("0b9c1e3a-5d6f-4a7b-8c9d-0e1f2a3b4c5")]
    [TestCase("0b9c1e3a-5d6f-4a7b-8c9d-0e1f2a3b4c5d0")]
    [TestCase("0b9c1e3a-5d6f-4a7b-8c9d-0e1f2a3b4c5d\n")]
    [TestCase(" 0b9c1e3a-5d6f-4a7b-8c9d-0e1f2a3b4c5d")]
    [TestCase("0b9c1e3a-5d6f-4a7b-8c9d-0e1f2a3b4c5g")]
    [TestCase("00000000-0000-0000-0000-000000000000")]
    [TestCase("../miauth")]
    [TestCase("0b9c1e3a-5d6f-4a7b-8c9d-0e1f2a3b4c5d/check")]
    public void Anything_else_is_refused(string? value)
    {
        MisskeySession.IsSession(value).ShouldBeFalse();
    }
}
