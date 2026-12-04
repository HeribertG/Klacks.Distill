// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Presentation.Constants;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace Klacks.Distill.Api.Presentation.Hosting;

/// <summary>
/// Serves the built web UI from the folder <c>Ui:RootPath</c> when it holds an <c>index.html</c>: files anonymously before
/// authentication (never below <c>/api</c>, also not behind leading slashes such as <c>//api/x.js</c>; dotfiles, hidden and system
/// files stay hidden), and the index page for every path without a file extension outside <c>/api</c>. A path whose first non-empty
/// segment is <c>api</c> but which does not start with <c>/api</c> (<c>//api/notes</c>) is answered 404 before anything else looks at it. The index page and the files below <c>/assets</c> (language files) are sent with <c>Cache-Control: no-cache</c>. A folder that is or contains the
/// application folder, or holds configuration files, is not served at all (<see cref="UiRootSafety"/>). An unknown <c>/api</c> path is
/// 404 behind the session and never the index page.
/// </summary>
public static class UiHostingSetup
{
    public static PhysicalFileProvider? FindUiFiles(this WebApplication app)
    {
        var configured = app.Configuration[UiHosting.RootPathKey];
        var root = Path.GetFullPath(
            string.IsNullOrWhiteSpace(configured) ? UiHosting.DefaultRootFolder : configured, app.Environment.ContentRootPath);
        if (File.Exists(Path.Combine(root, UiHosting.IndexFile)))
        {
            if (UiRootSafety.ExposesConfiguration(root, app.Environment.ContentRootPath))
            {
                app.Logger.LogWarning("The configured web UI folder would expose configuration files; the web UI is not hosted");
                return null;
            }

            return new PhysicalFileProvider(root);
        }

        app.Logger.LogInformation("No web UI build found; only the API is served");
        return null;
    }

    public static void UseDistillUiFiles(this WebApplication app, PhysicalFileProvider? uiFiles)
    {
        app.UseWhen(
            context => ApiPaths.IsApiPath(context.Request.Path) && !ApiPaths.IsCanonicalApiPath(context.Request.Path),
            branch => branch.Run(context =>
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return Task.CompletedTask;
            }));
        if (uiFiles is null)
        {
            return;
        }

        app.UseWhen(
            context => !ApiPaths.IsApiPath(context.Request.Path),
            branch => branch.UseStaticFiles(CreateOptions(uiFiles)));
    }

    public static void MapDistillFallbacks(this WebApplication app, PhysicalFileProvider? uiFiles)
    {
        app.MapFallback(ApiPaths.FallbackPattern, () => Results.NotFound());
        if (uiFiles is not null)
        {
            app.MapFallbackToFile(UiHosting.IndexFile, CreateOptions(uiFiles)).AllowAnonymous();
        }
    }

    private static StaticFileOptions CreateOptions(PhysicalFileProvider uiFiles) => new()
    {
        FileProvider = uiFiles,
        OnPrepareResponse = MarkUnhashedFilesForRevalidation,
    };

    private static void MarkUnhashedFilesForRevalidation(StaticFileResponseContext context)
    {
        if (string.Equals(context.File.Name, UiHosting.IndexFile, StringComparison.OrdinalIgnoreCase)
            || context.Context.Request.Path.StartsWithSegments(UiHosting.AssetsPath, StringComparison.OrdinalIgnoreCase))
        {
            context.Context.Response.Headers.CacheControl = UiHosting.IndexCacheControl;
        }
    }
}
