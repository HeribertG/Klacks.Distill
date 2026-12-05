// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the tile "Security: sign-ins" of the profile page: one page of the sign-in log, newest first. A newer page request
 * replaces an older one; a failed load becomes an i18n key, a 401 gives none (the sign-in page takes over). Provided by the tile, so
 * the data ends with it.
 * @param page - The page that is shown, starting at 1
 * @param pageSize - Rows per page of the tile
 * @param events - The loaded page with its loading and error state
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { SIGN_IN_EVENTS_PAGE_SIZE } from '../../domain/constants/sign-in-event-keys.constants';
import { FIRST_PAGE } from '../../domain/constants/paging.constants';
import { SignInEvent } from '../../domain/models/session/sign-in-event.interface';
import { DataSessionService } from '../../infrastructure/api/data-session.service';
import { PagedListLoader } from '../shared/paged-list-loader';

@Injectable()
export class SignInEventsPageService {
  private readonly api = inject(DataSessionService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly pageState = signal(FIRST_PAGE);

  readonly page = this.pageState.asReadonly();
  readonly pageSize = SIGN_IN_EVENTS_PAGE_SIZE;
  readonly events = new PagedListLoader<number, SignInEvent>((page) => this.api.signInEvents(page, this.pageSize), this.destroyRef);

  load(page: number = FIRST_PAGE): void {
    this.pageState.set(page);
    this.events.load(page);
  }
}
