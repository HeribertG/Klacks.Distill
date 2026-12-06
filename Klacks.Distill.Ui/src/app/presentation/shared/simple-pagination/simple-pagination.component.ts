// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Pagination bar with an optional total count. The current page is a two-way model, so a change is also emitted as pageChange.
 * ng-bootstrap names its first, previous, next and last links with fixed English labels ($localize, read once per
 * component type); after every render this bar writes the labels of the app's language onto those links instead.
 * @param collectionSize - Total number of entries
 * @param page - Current page, starting at 1 (two-way)
 * @param pageSize - Number of entries per page
 * @param maxSize - Maximum number of page links shown
 * @param rotate - Keeps the current page in the middle of the page links
 * @param ellipses - Shows ellipses for hidden pages
 * @param boundaryLinks - Shows links to the first and the last page
 * @param showSummary - Shows the total count in front of the page links; a bar that is not inline hides it (kept for measuring) as soon as the count and the page links together no longer fit into its width
 * @param summaryLabel - Translation key of the label in front of the total count
 * @param inline - Takes no margin of its own and no room at the end, for a bar that stands in a row with other things (a page title)
 */
import { afterEveryRender, ChangeDetectionStrategy, Component, DestroyRef, ElementRef, inject, input, model, signal } from '@angular/core';
import { NgbPaginationModule } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

const FIRST_KEY = 'pagination.first';
const PREVIOUS_KEY = 'pagination.previous';
const NEXT_KEY = 'pagination.next';
const LAST_KEY = 'pagination.last';
const ITEM_SELECTOR = 'ul.pagination > li';
const LINK_SELECTOR = 'a.page-link';
const ARIA_LABEL = 'aria-label';
const SUMMARY_SELECTOR = '.entry-info';
const BAR_SELECTOR = '.pagination';
const PAGES_SELECTOR = 'ngb-pagination';

@Component({
  selector: 'app-simple-pagination',
  templateUrl: './simple-pagination.component.html',
  styleUrls: ['./simple-pagination.component.scss'],
  imports: [NgbPaginationModule, TranslateModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class.inline-host]': 'inline()' },
})
export class SimplePaginationComponent {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  readonly inline = input(false);
  readonly collectionSize = input(0);
  readonly page = model(1);
  readonly pageSize = input(1);
  readonly maxSize = input(5);
  readonly rotate = input(true);
  readonly ellipses = input(false);
  readonly boundaryLinks = input(true);
  readonly showSummary = input(true);
  readonly summaryLabel = input('pagination.total');
  protected readonly summaryFits = signal(true);

  constructor() {
    afterEveryRender(() => {
      this.nameDirectionLinks();
      this.measureSummary();
    });
    if (typeof ResizeObserver !== 'undefined') {
      const observer = new ResizeObserver(() => this.measureSummary());
      observer.observe(this.host);
      this.destroyRef.onDestroy(() => observer.disconnect());
    }
  }

  onPageChange(event: number): void {
    this.page.set(event);
  }

  private measureSummary(): void {
    const summary = this.host.querySelector<HTMLElement>(SUMMARY_SELECTOR);
    const bar = this.host.querySelector<HTMLElement>(BAR_SELECTOR);
    const pages = this.host.querySelector<HTMLElement>(PAGES_SELECTOR);
    if (this.inline() || !summary || !bar || !pages) {
      this.summaryFits.set(true);
      return;
    }
    const gap = parseFloat(getComputedStyle(bar).columnGap) || 0;
    this.summaryFits.set(summary.offsetWidth + gap + pages.scrollWidth <= this.host.clientWidth);
  }

  private nameDirectionLinks(): void {
    const items = Array.from(this.host.querySelectorAll<HTMLElement>(ITEM_SELECTOR));
    const leading = this.boundaryLinks() ? [FIRST_KEY, PREVIOUS_KEY] : [PREVIOUS_KEY];
    const trailing = this.boundaryLinks() ? [NEXT_KEY, LAST_KEY] : [NEXT_KEY];
    if (items.length < leading.length + trailing.length) return;
    const directionItems = [...items.slice(0, leading.length), ...items.slice(items.length - trailing.length)];
    const keys = [...leading, ...trailing];
    directionItems.forEach((item, index) => {
      const label: string = this.translate.instant(keys[index]);
      const link = item.querySelector(LINK_SELECTOR);
      if (link && link.getAttribute(ARIA_LABEL) !== label) link.setAttribute(ARIA_LABEL, label);
    });
  }
}
