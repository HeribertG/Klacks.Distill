// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The profile picture of the owner, kept on the Distill server. url is the address the browser loads the picture from
 * (same origin, session cookie; the version of the session answer is part of it, so a new picture bypasses the browser
 * cache) and null while signed out or without a picture; after a sign-in the state is asked once from GET /api/session.
 * prepare checks a chosen file (size, first bytes, pixel size and pixel count from the header, then a real decode of the
 * bytes it has checked, typed by what they are, never by the declared type of the file) and hands back the decoded picture for the crop dialog, or the key of the refusal; nothing is sent. apply exports the chosen square as a JPEG of
 * at most 256 KB and sends it; remove deletes the picture. Both refresh the picture state and answer with the key of the
 * text to show when it failed: not reachable, not accepted (400, 415), too large (413), silent for 401 (the session
 * interceptor reacts), otherwise the generic text.
 * @param url - Address of the picture, or null when there is none
 * @param file - The chosen picture file
 * @param image - The decoded picture the crop dialog shows
 * @param region - The square of the picture to export
 */
import { computed, effect, inject, Injectable, untracked } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { profilePictureUrl } from '../../domain/constants/api-routes.constants';
import { PROFILE_PICTURE_SOURCE_MEDIA_TYPES } from '../../domain/constants/profile-picture.constants';
import { ProfilePictureErrorKeys } from '../../domain/constants/profile-picture-error-keys.constants';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { detectImageKind } from '../../domain/helpers/image-signature.helper';
import { fileContentError, fileSizeError, imageSizeError } from '../../domain/helpers/profile-picture-file-check.helper';
import { DecodedImage } from '../../domain/models/profile/decoded-image.interface';
import { DecodeOutcome } from '../../domain/models/profile/decode-outcome.type';
import { ProfilePictureResult } from '../../domain/models/profile/profile-picture-result.type';
import { SquareRegion } from '../../domain/models/profile/square-region.interface';
import { SessionState } from '../../domain/models/session/session-state.type';
import { DataProfilePictureService } from '../../infrastructure/api/data-profile-picture.service';
import { ImageEncoderService } from '../../infrastructure/media/image-encoder.service';
import { SessionService } from '../session/session.service';
import { statusOf } from '../shared/http-status.helper';

const SIGNED_IN: SessionState = 'SignedIn';
const SAVE_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: ProfilePictureErrorKeys.REJECTED,
  [HttpStatus.UNSUPPORTED_MEDIA_TYPE]: ProfilePictureErrorKeys.REJECTED,
  [HttpStatus.PAYLOAD_TOO_LARGE]: ProfilePictureErrorKeys.TOO_LARGE,
};
const DONE: ProfilePictureResult = { ok: true };

const failed = (errorKey: string | null): ProfilePictureResult => ({ ok: false, errorKey });

const failureOf = (error: unknown): ProfilePictureResult => {
  const status = statusOf(error);
  return failed(status === HttpStatus.UNAUTHORIZED ? null : errorKeyFor(status, SAVE_ERROR_KEYS));
};

@Injectable({ providedIn: 'root' })
export class ProfilePictureService {
  private readonly session = inject(SessionService);
  private readonly api = inject(DataProfilePictureService);
  private readonly encoder = inject(ImageEncoderService);

  readonly url = computed(() =>
    this.session.state() === SIGNED_IN && this.session.hasProfilePicture() ? profilePictureUrl(this.session.profilePictureVersion()) : null,
  );

  constructor() {
    effect(() => {
      if (this.session.state() === SIGNED_IN && !this.session.profilePictureInfoKnown()) {
        untracked(() => this.session.refreshProfilePicture().subscribe());
      }
    });
  }

  async prepare(file: File): Promise<DecodeOutcome> {
    const tooBig = fileSizeError(file.size);
    if (tooBig !== null) return { errorKey: tooBig };
    const bytes = await this.readBytes(file);
    if (bytes === null) return { errorKey: ProfilePictureErrorKeys.UNREADABLE };
    const refused = fileContentError(bytes);
    if (refused !== null) return { errorKey: refused };
    const kind = detectImageKind(bytes);
    if (kind === null) return { errorKey: ProfilePictureErrorKeys.TYPE };
    const image = await this.encoder.decode(new Blob([bytes as BlobPart], { type: PROFILE_PICTURE_SOURCE_MEDIA_TYPES[kind] }));
    if (image === null) return { errorKey: ProfilePictureErrorKeys.UNREADABLE };
    const oversized = imageSizeError(image);
    if (oversized !== null) {
      image.release();
      return { errorKey: oversized };
    }
    return { image };
  }

  async apply(image: DecodedImage, region: SquareRegion): Promise<ProfilePictureResult> {
    const picture = await this.exportJpeg(image, region);
    if (picture === null) return failed(ProfilePictureErrorKeys.UNREADABLE);
    try {
      await firstValueFrom(this.api.upload(picture));
    } catch (error) {
      return failureOf(error);
    }
    if (!(await firstValueFrom(this.session.refreshProfilePicture()))) {
      this.session.setProfilePicture(true, Math.max(Date.now(), this.session.profilePictureVersion() + 1));
    }
    return DONE;
  }

  async remove(): Promise<ProfilePictureResult> {
    try {
      await firstValueFrom(this.api.remove());
    } catch (error) {
      return failureOf(error);
    }
    this.session.setProfilePicture(false, 0);
    return DONE;
  }

  private async exportJpeg(image: DecodedImage, region: SquareRegion): Promise<Blob | null> {
    try {
      return await this.encoder.toJpeg(image, region);
    } catch {
      return null;
    }
  }

  private readBytes(file: File): Promise<Uint8Array | null> {
    return new Promise((resolve) => {
      const reader = new FileReader();
      reader.onload = () => resolve(new Uint8Array(reader.result as ArrayBuffer));
      reader.onerror = () => resolve(null);
      reader.readAsArrayBuffer(file);
    });
  }
}
