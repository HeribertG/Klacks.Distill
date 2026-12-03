// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Starts the MiAuth authorisation for a new Misskey server the owner typed. Its string form shows nothing of the input (the server
/// address is personal data).
/// </summary>
/// <param name="Input">The server address and the choices for the new account</param>
public sealed record StartMisskeyAuthorisationCommand(MisskeyServerInput Input) : IRequest<MisskeyAuthorisationStart>
{
    private bool PrintMembers(StringBuilder builder) => false;
}
