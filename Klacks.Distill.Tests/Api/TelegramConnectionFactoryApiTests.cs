// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// No API test can reach Telegram: the started test API resolves the Telegram connection factory to one that refuses to create a
/// connection.
/// </summary>
[TestFixture]
public class TelegramConnectionFactoryApiTests
{
    [Test]
    public void The_test_api_never_creates_a_real_telegram_connection()
    {
        using var factory = new DistillApiFactory();

        factory.Services.GetRequiredService<ITelegramConnectionFactory>().ShouldBeOfType<UnreachableTelegramConnectionFactory>();
    }
}
