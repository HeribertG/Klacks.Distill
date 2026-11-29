// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Klacks.Distill.Api.Presentation.Hosting;

/// <summary>
/// Takes the form value providers away from an action whose body is read by the action itself (raw audio). Without it the framework
/// reads the body as a form before the action runs whenever the content type is <c>multipart/form-data</c> or form-encoded, so a
/// wrong content type would be answered 400 (or would buffer the body) instead of 415.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class NoFormValueProvidersAttribute : Attribute, IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        context.ValueProviderFactories.RemoveType<FormValueProviderFactory>();
        context.ValueProviderFactories.RemoveType<FormFileValueProviderFactory>();
        context.ValueProviderFactories.RemoveType<JQueryFormValueProviderFactory>();
    }

    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }
}
