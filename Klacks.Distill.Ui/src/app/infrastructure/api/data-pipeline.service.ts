// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the pipeline for the UI: start a pass in the background (202) and read its status. The synchronous
 * POST /api/pipeline/run is for the scripts and is not used here.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { PipelineStatus } from '../../domain/models/pipeline/pipeline-status.interface';

@Injectable({ providedIn: 'root' })
export class DataPipelineService {
  private readonly http = inject(HttpClient);

  start(): Observable<void> {
    return this.http.post<void>(ApiRoutes.PIPELINE_START, null);
  }

  status(): Observable<PipelineStatus> {
    return this.http.get<PipelineStatus>(ApiRoutes.PIPELINE_STATUS);
  }
}
