// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// The owner's routes of the channel vault: the overview, the download of the packed browser extension of this installation (404 when
/// it has none), the one-time pairing code for a browser extension, the revocation of a paired device and the deletion of the vault.
/// The owner's session is required; a device token is never accepted here. The pairing code and
/// the deletion need a fresh sign-in on an unrestricted session, the revocation an unrestricted session. The code is in the answer of
/// the create request only. The server holds ciphertext only, so no route reads or writes a login.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/vault")]
[RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
public sealed class ChannelVaultController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<VaultOverview> GetOverview(CancellationToken cancellationToken) =>
        mediator.Send(new GetVaultOverviewQuery(), cancellationToken);

    /// <response code="200">The zip of the extension, as an attachment.</response>
    /// <response code="404">This installation has no packed extension (a development checkout).</response>
    [HttpGet("extension")]
    public async Task<IActionResult> DownloadExtension(CancellationToken cancellationToken)
    {
        var path = await mediator.Send(new GetVaultExtensionPackageQuery(), cancellationToken);
        return path is null ? NotFound() : PhysicalFile(path, VaultExtensionDownload.MediaType, VaultExtensionDownload.FileName);
    }

    /// <response code="201">Created. Body: the code (for example <c>ABCD-EFGH</c>) and the time it stops working.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HttpPost("pairing-code")]
    public async Task<IActionResult> CreatePairingCode(CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await mediator.Send(new CreateVaultPairingCodeCommand(), cancellationToken));

    /// <response code="204">Revoked (also when it was revoked before).</response>
    /// <response code="404">No device has this id.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpDelete("devices/{id:guid}")]
    public async Task<IActionResult> RevokeDevice(Guid id, CancellationToken cancellationToken) =>
        await mediator.Send(new RevokeVaultDeviceCommand(id), cancellationToken) ? NoContent() : NotFound();

    /// <response code="204">Every entry and the vault row are deleted; paired devices stay and see a new, empty vault.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HttpDelete]
    public async Task<IActionResult> DeleteVault(CancellationToken cancellationToken)
    {
        await mediator.Send(new DeleteVaultCommand(), cancellationToken);
        return NoContent();
    }
}
