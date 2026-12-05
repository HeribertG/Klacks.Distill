// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Draws a QR code in the page, from a text, without any network and without HTML strings: the library uqr (pinned exactly, no
 * dependencies) only computes the module matrix with error correction M (raised when the size allows) and a quiet zone of four
 * modules; the component draws one SVG square per dark module through attribute bindings, on a white square, so it stays dark on
 * light in every colour theme. The text is a secret while it is valid (a WhatsApp or Signal link code): it is never logged, never
 * put into an attribute, a title or an address, and the matrix lives only as long as this component, which the dialog shows only
 * while the link is in its step. The accessible name is only a fixed i18n text, by default linked-device.link.qr-label ("QR-Code zum
 * Koppeln", "QR code for pairing"). When the text cannot be encoded
 * (too long, or not encodable), a short notice takes the place of the code.
 * @param data - The text to encode
 * @param labelKey - i18n key of the accessible name (default: the pairing label of the linked devices)
 */
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { encode } from 'uqr';
import { QrMatrix } from './qr-matrix.interface';

const VIEW_BOX_ORIGIN = '0 0';
const QR_BORDER_MODULES = 4;
const QR_ERROR_CORRECTION = 'M';
const DEFAULT_LABEL_KEY = 'linked-device.link.qr-label';

@Component({
  selector: 'app-qr-code',
  imports: [TranslateModule],
  templateUrl: './qr-code.component.html',
  styleUrl: './qr-code.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class QrCodeComponent {
  readonly data = input.required<string>();
  readonly labelKey = input<string>(DEFAULT_LABEL_KEY);

  protected readonly matrix = computed<QrMatrix | null>(() => {
    try {
      const qr = encode(this.data(), {
        ecc: QR_ERROR_CORRECTION,
        boostEcc: true,
        border: QR_BORDER_MODULES,
      });
      const dark = qr.data.flatMap((row, y) => row.flatMap((isDark, x) => (isDark ? [{ x, y }] : [])));
      return { size: qr.size, dark };
    } catch {
      return null;
    }
  });

  protected readonly viewBox = computed(() => {
    const size = this.matrix()?.size ?? 0;
    return `${VIEW_BOX_ORIGIN} ${size} ${size}`;
  });
}
