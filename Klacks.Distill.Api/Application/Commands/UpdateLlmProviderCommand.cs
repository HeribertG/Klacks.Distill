// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <param name="ProviderId">The provider to change</param>
/// <param name="Input">The fields to change</param>
/// <param name="Device">The device and address of the request, for the sign-in log when the endpoint changes</param>
/// <param name="SessionId">The session of the request, or null</param>
public sealed record UpdateLlmProviderCommand(string ProviderId, LlmProviderUpdateInput Input, SignInDevice Device, Guid? SessionId)
    : IRequest<UpdateLlmProviderResult>;
