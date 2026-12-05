// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// Registers the database context of Distill (PostgreSQL, snake case names) with the connection string <c>ConnectionStrings:Default</c>;
/// the API and the reset from the command line use the same registration, so they always reach the same database.
/// </summary>
public static class DistillDatabaseSetup
{
    public const string ConnectionStringName = "Default";

    /// <param name="services">The service collection that receives the context</param>
    /// <param name="configuration">Application configuration; supplies the connection string</param>
    public static IServiceCollection AddDistillDatabase(this IServiceCollection services, IConfiguration configuration) =>
        services.AddDbContext<DistillDbContext>(options => options
            .UseNpgsql(configuration.GetConnectionString(ConnectionStringName))
            .UseSnakeCaseNamingConvention());
}
