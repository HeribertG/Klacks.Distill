// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Network;

/// <summary>
/// One allowed request shape of a read-only client: the method and the path template.
/// </summary>
/// <param name="Method">The HTTP method; <see cref="ReadOnlyHttpAllowList"/> accepts only GET in this stage</param>
/// <param name="Template">The path template, such as <c>v0/item/{item}.json</c></param>
public sealed record AllowedRoute(HttpMethod Method, string Template);
