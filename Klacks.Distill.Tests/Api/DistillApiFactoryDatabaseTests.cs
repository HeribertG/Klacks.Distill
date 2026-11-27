// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class DistillApiFactoryDatabaseTests
{
    [Test]
    public void The_api_under_test_uses_the_guarded_test_database_whatever_its_configuration_says()
    {
        using var factory = new DistillApiFactory();
        using var scope = factory.Services.CreateScope();

        var connection = scope.ServiceProvider.GetRequiredService<DistillDbContext>().Database.GetConnectionString();

        new NpgsqlConnectionStringBuilder(connection).Database.ShouldBe(TestDatabaseGuard.RequiredDatabaseName);
    }
}
