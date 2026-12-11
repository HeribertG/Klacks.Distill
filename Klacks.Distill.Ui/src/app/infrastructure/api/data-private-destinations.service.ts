// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the approved private destinations: read the list, look up what an address, a network or a server name leads to,
 * approve an address or network, change the port and the note of an entry and remove one. Every write is sent once, with no
 * retry; the request-guard header comes from the interceptor.
 * @param body - The text to look up, the address or network to approve with its port and note, or the new port and note
 * @param id - The id of an entry
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes, privateDestinationUrl } from '../../domain/constants/api-routes.constants';
import { PrivateDestination } from '../../domain/models/private-destinations/private-destination.interface';
import { PrivateDestinationAddRequest } from '../../domain/models/private-destinations/private-destination-add-request.interface';
import { PrivateDestinationCandidates } from '../../domain/models/private-destinations/private-destination-candidates.interface';
import { PrivateDestinationResolveRequest } from '../../domain/models/private-destinations/private-destination-resolve-request.interface';
import { PrivateDestinationUpdateRequest } from '../../domain/models/private-destinations/private-destination-update-request.interface';
import { PrivateDestinations } from '../../domain/models/private-destinations/private-destinations.interface';

@Injectable({ providedIn: 'root' })
export class DataPrivateDestinationsService {
  private readonly http = inject(HttpClient);

  list(): Observable<PrivateDestinations> {
    return this.http.get<PrivateDestinations>(ApiRoutes.PRIVATE_DESTINATIONS);
  }

  resolve(body: PrivateDestinationResolveRequest): Observable<PrivateDestinationCandidates> {
    return this.http.post<PrivateDestinationCandidates>(ApiRoutes.PRIVATE_DESTINATIONS_RESOLVE, body);
  }

  add(body: PrivateDestinationAddRequest): Observable<PrivateDestination> {
    return this.http.post<PrivateDestination>(ApiRoutes.PRIVATE_DESTINATIONS, body);
  }

  update(id: string, body: PrivateDestinationUpdateRequest): Observable<PrivateDestination> {
    return this.http.put<PrivateDestination>(privateDestinationUrl(id), body);
  }

  remove(id: string): Observable<void> {
    return this.http.delete<void>(privateDestinationUrl(id));
  }
}
