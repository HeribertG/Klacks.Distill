// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();

var app = builder.Build();
app.MapControllers();
app.Run();
