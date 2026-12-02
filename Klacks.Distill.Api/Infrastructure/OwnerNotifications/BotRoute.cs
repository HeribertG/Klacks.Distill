// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.OwnerNotifications;

/// <summary>
/// One allowed call of the bot client: its method, whether it carries a body, and the query keys it may carry.
/// </summary>
/// <param name="Method">The one HTTP method of the call</param>
/// <param name="HasBody">True when the call carries a JSON body, false when it carries none</param>
/// <param name="QueryKeys">The query keys the call may carry, each at most once</param>
internal sealed record BotRoute(HttpMethod Method, bool HasBody, IReadOnlySet<string> QueryKeys);
