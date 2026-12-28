import { Routes } from '@angular/router';
import { onlineOnlyGuard } from '../offline/offline.guards';
import { NotificationsComponent } from './notifications.component';

export const routes: Routes = [
  {
    path: 'notifications',
    component: NotificationsComponent,
    canActivate: [onlineOnlyGuard],
  },
];
