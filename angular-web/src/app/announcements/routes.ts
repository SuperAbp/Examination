import { Routes } from '@angular/router';
import { onlineOnlyGuard } from '../offline/offline.guards';
import { AnnouncementsComponent } from './announcements.component';
import { AnnouncementDetailComponent } from './detail/detail.component';

export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    component: AnnouncementsComponent,
    canActivate: [onlineOnlyGuard],
  },
  {
    path: ':id',
    component: AnnouncementDetailComponent,
    canActivate: [onlineOnlyGuard],
  },
];
