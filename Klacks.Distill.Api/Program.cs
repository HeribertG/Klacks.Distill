// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Background;
using Klacks.Distill.Api.Infrastructure.Llm;
using Klacks.Distill.Api.Infrastructure.Mail;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Api.Infrastructure.Time;
using Klacks.Distill.Api.Presentation.Middleware;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddMediator(typeof(Program).Assembly);

builder.Services.AddDbContext<DistillDbContext>(options => options
    .UseNpgsql(builder.Configuration.GetConnectionString("Default"))
    .UseSnakeCaseNamingConvention());

var keyRingPath = builder.Configuration["Security:KeyRingPath"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "keyring");
builder.Services.AddDataProtection()
    .SetApplicationName("Klacks.Distill")
    .PersistKeysToFileSystem(new DirectoryInfo(keyRingPath));
builder.Services.AddSingleton<ISecretProtector, DataProtectionSecretProtector>();

builder.Services.AddHttpClient(
    LlmProviderFactory.HttpClientName,
    client => client.Timeout = TimeSpan.FromMinutes(LlmProviderFactory.HttpTimeoutMinutes));
builder.Services.AddScoped<ILlmSettingsRepository, LlmSettingsRepository>();
builder.Services.AddScoped<LlmProviderPresetSeeder>();
builder.Services.AddScoped<ILlmProviderFactory, LlmProviderFactory>();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ISourceReader, ImapSourceReader>();
builder.Services.AddSingleton<IMessageDistiller, MessageDistiller>();

builder.Services.Configure<DistillOptions>(builder.Configuration.GetSection(DistillOptions.SectionName));
builder.Services.AddSingleton<IDistillClock, DistillClock>();
builder.Services.AddScoped<ISourceAccountRepository, SourceAccountRepository>();
builder.Services.AddScoped<IMessageRepository, MessageRepository>();
builder.Services.AddScoped<ILlmUsageRepository, LlmUsageRepository>();
builder.Services.AddScoped<IDistillPipeline, DistillPipeline>();
builder.Services.AddHostedService<DistillPollingService>();

var app = builder.Build();

if (!EF.IsDesignTime)
{
    await using var startupScope = app.Services.CreateAsyncScope();
    await startupScope.ServiceProvider.GetRequiredService<DistillDbContext>().Database.MigrateAsync();
    await startupScope.ServiceProvider.GetRequiredService<LlmProviderPresetSeeder>().SeedAsync(CancellationToken.None);
}

app.UseExceptionHandler();
app.UseMiddleware<RequestGuardMiddleware>();
app.MapControllers();
app.Run();