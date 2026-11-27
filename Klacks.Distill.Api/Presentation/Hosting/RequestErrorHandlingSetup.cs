// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Builder;

namespace Klacks.Distill.Api.Presentation.Hosting;

/// <summary>
/// Tells the exception handler that a request the server refuses on its own (a body over its limit, a malformed request) is a
/// mistake of the client and not of the server: the answer carries the status code of the refusal (for example 413) instead of 500, and
/// the request is not logged as an unhandled exception with a stack trace. Every other exception stays a 500 and is logged as before.
/// </summary>
public static class RequestErrorHandlingSetup
{
    public static IServiceCollection AddDistillRequestErrorHandling(this IServiceCollection services) =>
        services.Configure<ExceptionHandlerOptions>(options =>
        {
            options.StatusCodeSelector = exception =>
                exception is BadHttpRequestException refusal ? refusal.StatusCode : StatusCodes.Status500InternalServerError;
            options.SuppressDiagnosticsCallback = context => context.Exception is BadHttpRequestException;
        });
}
