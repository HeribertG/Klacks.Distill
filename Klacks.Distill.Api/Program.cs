// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();

builder.Services.AddDbContext<DistillDbContext>(options => options
    .UseNpgsql(builder.Configuration.GetConnectionString("Default"))
    .UseSnakeCaseNamingConvention());

var keyRingPath = builder.Configuration["Security:KeyRingPath"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "keyring");
builder.Services.AddDataProtection()
    .SetApplicationName("Klacks.Distill")
    .PersistKeysToFileSystem(new DirectoryInfo(keyRingPath));
builder.Services.AddSingleton<ISecretProtector, DataProtectionSecretProtector>();

var app = builder.Build();
app.MapControllers();
app.Run();