// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Pagination bar with an optional total count. The current page is a two-way model, so a change is also emitted as pageChange.
 * @param collectionSize - Total number of entries
 * @param page - Current page, starting at 1 (two-way)
 * @param pageSize - Number of entries per page
 * @param maxSize - Maximum number of page links shown
 * @param rotate - Keeps the current page in the middle of the page links
 * @param ellipses - Shows ellipses for hidden pages
 * @param boundaryLinks - Shows links to the first and the last page
 * @param showSummary - Shows the total count in front of the page links
 * @param summaryLabel - Translation key of the label in front of the total count
 */
import { ChangeDetectionStrategy, Component, input, model } from '@angular/core';
import { NgbPaginationModule } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';

@Component({
  selector: 'app-simple-pagination',
  templateUrl: './simple-pagination.component.html',
  styleUrls: ['./simple-pagination.component.scss'],
  imports: [NgbPaginationModule, TranslateModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SimplePaginationComponent {
  readonly collectionSize = input(0);
  readonly page = model(1);
  readonly pageSize = input(1);
  readonly maxSize = input(5);
  readonly rotate = input(true);
  readonly ellipses = input(false);
  readonly boundaryLinks = input(true);
  readonly showSummary = input(true);
  readonly summaryLabel = input('pagination.total');

  onPageChange(event: number): void {
    this.page.set(event);
  }
}
