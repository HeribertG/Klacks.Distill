// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog to choose the square of a picture for the profile picture. The picture is drawn on a canvas in a square viewport
 * with a round mask (the picture is shown round everywhere); it is moved by dragging or with the arrow keys and zoomed with
 * the slider, the two buttons or the keys + and - while the viewport has the focus. "Apply" exports the visible square as a
 * JPEG and sends it; while that runs the dialog cannot be left or sent again, a refusal (also a failure of the export itself) is
 * shown in the dialog and the dialog stays open, and on success it closes. The decoded picture is released when the dialog ends. Open it with openGuardedDialog
 * and hand the decoded picture to image in configure.
 * @param image - The decoded picture to crop (set by the opener)
 * @param busy - True while the picture is exported and sent
 * @param errorKey - i18n key of the refusal of the last try; null when there is none
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, ElementRef, inject, signal, viewChild } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { ProfilePictureService } from '../../../../application/profile/profile-picture.service';
import {
  CROP_CENTER_FRACTION,
  CROP_KEY_MOVE_PIXELS,
  CROP_KEYS,
  CROP_MAX_ZOOM,
  CROP_MIN_ZOOM,
  CROP_VIEWPORT_PIXELS,
  CROP_ZOOM_SLIDER_STEP,
  CROP_ZOOM_STEP,
  PERCENT,
  POINTER_PRIMARY_BUTTON,
  PROFILE_PICTURE_HINT_PARAMS,
} from '../../../../domain/constants/profile-picture.constants';
import { initialView, panned, regionOf, zoomed } from '../../../../domain/helpers/crop-view.helper';
import { ProfilePictureErrorKeys } from '../../../../domain/constants/profile-picture-error-keys.constants';
import { ProfilePictureResult } from '../../../../domain/models/profile/profile-picture-result.type';
import { CropView } from '../../../../domain/models/profile/crop-view.interface';
import { DecodedImage } from '../../../../domain/models/profile/decoded-image.interface';
import { IconCommandDirective } from '../../../shared/icon-command/icon-command.directive';
import { PROFILE_PICTURE_ICONS } from '../profile-picture/profile-picture-icons.constants';

const FALLBACK_VIEW: CropView = { zoom: CROP_MIN_ZOOM, centerX: CROP_CENTER_FRACTION, centerY: CROP_CENTER_FRACTION };

const KEY_MOVES: Readonly<Record<string, readonly [number, number]>> = {
  [CROP_KEYS.left]: [-CROP_KEY_MOVE_PIXELS, 0],
  [CROP_KEYS.right]: [CROP_KEY_MOVE_PIXELS, 0],
  [CROP_KEYS.up]: [0, -CROP_KEY_MOVE_PIXELS],
  [CROP_KEYS.down]: [0, CROP_KEY_MOVE_PIXELS],
};
const ZOOM_IN_KEYS: readonly string[] = CROP_KEYS.zoomIn;
const ZOOM_OUT_KEYS: readonly string[] = CROP_KEYS.zoomOut;
const UNREADABLE: ProfilePictureResult = { ok: false, errorKey: ProfilePictureErrorKeys.UNREADABLE };

@Component({
  selector: 'app-profile-picture-crop-dialog',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective],
  templateUrl: './profile-picture-crop-dialog.component.html',
  styleUrl: './profile-picture-crop-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfilePictureCropDialogComponent {
  private readonly picture = inject(ProfilePictureService);
  private readonly canvas = viewChild<ElementRef<HTMLCanvasElement>>('canvas');
  private readonly adjusted = signal<CropView | null>(null);
  private dragFrom: { x: number; y: number } | null = null;

  readonly activeModal = inject(NgbActiveModal);
  readonly image = signal<DecodedImage | null>(null);
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly viewportPixels = CROP_VIEWPORT_PIXELS;
  readonly minZoom = CROP_MIN_ZOOM;
  readonly maxZoom = CROP_MAX_ZOOM;
  readonly zoomSliderStep = CROP_ZOOM_SLIDER_STEP;
  readonly zoomStep = CROP_ZOOM_STEP;
  readonly hintParams = PROFILE_PICTURE_HINT_PARAMS;
  readonly icons = PROFILE_PICTURE_ICONS;
  readonly view = computed(() => {
    const image = this.image();
    return this.adjusted() ?? (image ? initialView(image) : FALLBACK_VIEW);
  });
  readonly zoomPercent = computed(() => Math.round(this.view().zoom * PERCENT));
  readonly zoomValueParams = computed(() => ({ percent: this.zoomPercent() }));

  constructor() {
    effect(() => {
      const canvas = this.canvas()?.nativeElement;
      const image = this.image();
      if (!canvas || !image) return;
      if (canvas.width !== CROP_VIEWPORT_PIXELS) canvas.width = CROP_VIEWPORT_PIXELS;
      if (canvas.height !== CROP_VIEWPORT_PIXELS) canvas.height = CROP_VIEWPORT_PIXELS;
      image.paint(canvas, regionOf(image, this.view()));
    });
    inject(DestroyRef).onDestroy(() => this.image()?.release());
  }

  startDrag(event: PointerEvent): void {
    if (this.busy() || event.button !== POINTER_PRIMARY_BUTTON) return;
    this.dragFrom = { x: event.clientX, y: event.clientY };
    (event.currentTarget as HTMLElement).setPointerCapture?.(event.pointerId);
  }

  drag(event: PointerEvent): void {
    if (this.dragFrom === null) return;
    this.pan(event.clientX - this.dragFrom.x, event.clientY - this.dragFrom.y);
    this.dragFrom = { x: event.clientX, y: event.clientY };
  }

  endDrag(): void {
    this.dragFrom = null;
  }

  onKey(event: KeyboardEvent): void {
    if (this.busy()) return;
    const move = KEY_MOVES[event.key];
    if (move) this.pan(move[0], move[1]);
    else if (ZOOM_IN_KEYS.includes(event.key)) this.zoomBy(CROP_ZOOM_STEP);
    else if (ZOOM_OUT_KEYS.includes(event.key)) this.zoomBy(-CROP_ZOOM_STEP);
    else return;
    event.preventDefault();
  }

  zoomBy(step: number): void {
    if (this.busy()) return;
    this.setZoom(this.view().zoom + step);
  }

  onZoomInput(event: Event): void {
    this.setZoom(Number((event.target as HTMLInputElement).value));
  }

  async apply(): Promise<void> {
    const image = this.image();
    if (image === null || this.busy()) return;
    this.busy.set(true);
    this.errorKey.set(null);
    let result: ProfilePictureResult;
    try {
      result = await this.picture.apply(image, regionOf(image, this.view()));
    } catch {
      result = UNREADABLE;
    } finally {
      this.busy.set(false);
    }
    if (result.ok) this.activeModal.close(true);
    else this.errorKey.set(result.errorKey);
  }

  cancel(): void {
    this.activeModal.dismiss();
  }

  private pan(deltaX: number, deltaY: number): void {
    const image = this.image();
    if (image) this.adjusted.set(panned(image, this.view(), CROP_VIEWPORT_PIXELS, deltaX, deltaY));
  }

  private setZoom(zoom: number): void {
    const image = this.image();
    if (image) this.adjusted.set(zoomed(image, this.view(), zoom));
  }
}
