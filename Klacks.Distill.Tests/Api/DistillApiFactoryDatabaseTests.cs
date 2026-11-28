// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The database of the API under test: the guarded test database whatever the configuration says, and the application's own
/// database options (as <c>Program</c> registers them) use an execution strategy that never retries. Four repository methods open
/// their own transactions (the REPEATABLE READ note counts and bulk done, the LLM settings write and a message write), which a
/// retrying strategy refuses outright; neither test opens a connection.
/// </summary>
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

    [Test]
    public void The_applications_own_database_options_never_retry_a_failed_command()
    {
        using var factory = new DistillApiFactory();
        var services = factory.Services;
        var builder = new DbContextOptionsBuilder<DistillDbContext>();

        factory.ApplicationDatabaseConfigurations.ShouldNotBeEmpty();
        foreach (var descriptor in factory.ApplicationDatabaseConfigurations)
        {
            var configuration = (IDbContextOptionsConfiguration<DistillDbContext>)(descriptor.ImplementationInstance
                ?? descriptor.ImplementationFactory?.Invoke(services)
                ?? throw new InvalidOperationException("A database option registration has neither an instance nor a factory."));
            configuration.Configure(services, builder);
        }

        using var context = new DistillDbContext(builder.Options);
        context.Database.CreateExecutionStrategy().RetriesOnFailure.ShouldBeFalse();
    }
}
