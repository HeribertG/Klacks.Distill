// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Routes } from '@angular/router';
import { ShellComponent } from './presentation/surface/shell/shell.component';

export const routes: Routes = [
  { path: '', component: ShellComponent, children: [] },
  { path: '**', redirectTo: '' },
];
