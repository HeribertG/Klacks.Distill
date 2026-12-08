// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the run of the setup playbook again after every request whose answer can move it on the server: the address proposal, a
 * write to the mail accounts (new account, connection test, password), the Microsoft sign-in, the linked-device links (also the
 * read of one link, which reports the link's state) and the writes of the chat kinds that create an account (Slack, Mastodon,
 * Hacker News, the polls of Misskey and Discourse, the Telegram sign-in). It also reads again after a refused request, because a
 * failure is counted in the run. The run service is asked for only when a watched request passes, so its own requests never need it.
 */
import { HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { finalize } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { SetupPlaybookRunService } from './setup-playbook-run.service';

const READ_METHOD = 'GET';
const SEGMENT_SEPARATOR = '/';
const WRITES_WATCHED: readonly string[] = [
  ApiRoutes.MAILBOX_PROPOSAL,
  ApiRoutes.SOURCE_ACCOUNTS,
  ApiRoutes.MICROSOFT_SIGN_INS,
  ApiRoutes.LINKED_DEVICE_LINKS,
  ApiRoutes.SLACK_ACCOUNTS,
  ApiRoutes.MASTODON_ACCOUNTS,
  ApiRoutes.HACKER_NEWS_ACCOUNTS,
  ApiRoutes.MISSKEY_ACCOUNTS,
  ApiRoutes.DISCOURSE_ACCOUNTS,
  ApiRoutes.TELEGRAM_SIGN_INS,
];
const READS_WATCHED: readonly string[] = [ApiRoutes.LINKED_DEVICE_LINKS + SEGMENT_SEPARATOR];

function watches(request: HttpRequest<unknown>): boolean {
  const prefixes = request.method === READ_METHOD ? READS_WATCHED : WRITES_WATCHED;
  return prefixes.some((prefix) => request.url.startsWith(prefix));
}

export const setupPlaybookRefreshInterceptor: HttpInterceptorFn = (request, next) => {
  if (!watches(request)) return next(request);
  const runs = inject(SetupPlaybookRunService);
  return next(request).pipe(finalize(() => runs.refresh()));
};
