// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the profile picture route. The picture itself is shown by the browser from the URL (profilePictureUrl,
 * same origin, session cookie), so there is no read here: upload sends the raw JPEG bytes as the body (no multipart) and
 * remove deletes the picture.
 * @param picture - The JPEG made by the crop dialog (at most 256 KB)
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { PROFILE_PICTURE_MEDIA_TYPE } from '../../domain/constants/profile-picture.constants';

const CONTENT_TYPE = 'Content-Type';

@Injectable({ providedIn: 'root' })
export class DataProfilePictureService {
  private readonly http = inject(HttpClient);

  upload(picture: Blob): Observable<void> {
    return this.http.put<void>(ApiRoutes.PROFILE_PICTURE, picture, { headers: { [CONTENT_TYPE]: PROFILE_PICTURE_MEDIA_TYPE } });
  }

  remove(): Observable<void> {
    return this.http.delete<void>(ApiRoutes.PROFILE_PICTURE);
  }
}
