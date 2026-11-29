// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tile "Profilbild" of the profile page, built like the sister product's tile: without a picture a label and a large square
 * zone with a dashed border (one button: a click or the keyboard opens the file chooser, a file dropped on it is taken);
 * with a picture the round picture and the icon command remove (the zone is hidden, so a picture is replaced by removing it
 * first). Before anything opens, the file is checked (JPEG, PNG, GIF or WebP by its first bytes, at most 5 MB, readable, not
 * too many pixels); a refusal is shown in words below the zone. A good file opens the crop dialog (zoom and move); the picture is
 * stored on the Distill server when the dialog applies it; a toast says so and the focus moves to the remove command (the zone
 * is gone). Remove deletes the picture on the server, says so in a toast and moves the focus to the zone. The zone and the
 * remove command stay focusable while busy (aria-disabled, the click is ignored), so the focus is never lost.
 * The hint states what is accepted and that the picture is stored on the Distill server.
 * @param busy - True while a chosen file is checked or the picture is being removed
 * @param errorKey - i18n key of the refusal to show; null when there is none
 * @param dragging - True while a file is held over the zone
 */
import { afterNextRender, ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, Injector, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { take } from 'rxjs';
import { ProfilePictureService } from '../../../../application/profile/profile-picture.service';
import {
  PROFILE_PICTURE_ACCEPT,
  PROFILE_PICTURE_HINT_PARAMS,
  PROFILE_PICTURE_PREVIEW_ICON_PIXELS,
  PROFILE_PICTURE_PREVIEW_PIXELS,
} from '../../../../domain/constants/profile-picture.constants';
import { DecodedImage } from '../../../../domain/models/profile/decoded-image.interface';
import { openGuardedDialog } from '../../../shared/dialog/open-guarded-dialog.helper';
import { IconCommandDirective } from '../../../shared/icon-command/icon-command.directive';
import { ProfileAvatarComponent } from '../../../shared/profile-avatar/profile-avatar.component';
import { ToastService } from '../../../toast/toast.service';
import { ProfilePictureCropDialogComponent } from '../profile-picture-crop-dialog/profile-picture-crop-dialog.component';
import { PROFILE_PICTURE_ICONS } from './profile-picture-icons.constants';

const CROP_TITLE_ID = 'profile-picture-crop-title';
const REMOVED_KEY = 'profile.picture.removed';
const SAVED_KEY = 'profile.picture.saved';

@Component({
  selector: 'app-profile-picture',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, ProfileAvatarComponent],
  templateUrl: './profile-picture.component.html',
  styleUrl: './profile-picture.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfilePictureComponent {
  private readonly picture = inject(ProfilePictureService);
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly uploadZone = viewChild<ElementRef<HTMLButtonElement>>('uploadZone');
  private readonly removeButton = viewChild<ElementRef<HTMLButtonElement>>('removeButton');
  private ended = false;

  readonly hasPicture = computed(() => this.picture.url() !== null);
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly dragging = signal(false);
  readonly accept = PROFILE_PICTURE_ACCEPT;
  readonly hintParams = PROFILE_PICTURE_HINT_PARAMS;
  readonly previewPixels = PROFILE_PICTURE_PREVIEW_PIXELS;
  readonly previewIconPixels = PROFILE_PICTURE_PREVIEW_ICON_PIXELS;
  readonly icons = PROFILE_PICTURE_ICONS;

  constructor() {
    this.destroyRef.onDestroy(() => (this.ended = true));
  }

  openFileChooser(input: HTMLInputElement): void {
    if (!this.busy()) input.click();
  }

  onFileChosen(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.item(0) ?? null;
    input.value = '';
    if (file !== null) void this.choose(file);
  }

  onDragOver(event: DragEvent): void {
    event.preventDefault();
    if (!this.busy()) this.dragging.set(true);
  }

  onDragLeave(): void {
    this.dragging.set(false);
  }

  onDrop(event: DragEvent): void {
    event.preventDefault();
    this.dragging.set(false);
    const file = event.dataTransfer?.files.item(0) ?? null;
    if (file !== null) void this.choose(file);
  }

  async remove(): Promise<void> {
    if (this.busy()) return;
    this.busy.set(true);
    this.errorKey.set(null);
    const result = await this.picture.remove();
    this.busy.set(false);
    if (result.ok) {
      this.toast.showSuccess(this.translate.instant(REMOVED_KEY));
      this.focusAfterRender(this.uploadZone);
    } else {
      this.errorKey.set(result.errorKey);
    }
  }

  private async choose(file: File): Promise<void> {
    if (this.busy()) return;
    this.busy.set(true);
    this.errorKey.set(null);
    const outcome = await this.picture.prepare(file);
    this.busy.set(false);
    if ('errorKey' in outcome) {
      this.errorKey.set(outcome.errorKey);
    } else if (this.ended) {
      outcome.image.release();
    } else {
      this.openCrop(outcome.image);
    }
  }

  private openCrop(image: DecodedImage): void {
    const dialog = openGuardedDialog(this.modal, ProfilePictureCropDialogComponent, {
      injector: this.injector,
      titleId: CROP_TITLE_ID,
      staticBackdrop: true,
      configure: (crop) => crop.image.set(image),
    });
    let saved = false;
    dialog.closed.pipe(take(1), takeUntilDestroyed(this.destroyRef)).subscribe(() => (saved = true));
    dialog.hidden.pipe(take(1), takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      if (saved) this.afterSaved();
    });
  }

  private afterSaved(): void {
    this.toast.showSuccess(this.translate.instant(SAVED_KEY));
    this.focusAfterRender(this.removeButton);
  }

  private focusAfterRender(target: () => ElementRef<HTMLElement> | undefined): void {
    afterNextRender(() => target()?.nativeElement.focus(), { injector: this.injector });
  }
}
