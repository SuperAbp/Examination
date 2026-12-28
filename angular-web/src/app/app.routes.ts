import { Routes } from '@angular/router';
import { offlineAwareAuthGuard, onlineOnlyGuard } from './offline/offline.guards';

export const APP_ROUTES: Routes = [
  {
    path: '',
    pathMatch: 'full',
    canActivate: [offlineAwareAuthGuard],
    loadComponent: () => import('./home/home.component').then(c => c.HomeComponent),
  },
  {
    path: 'offline-unavailable',
    loadComponent: () =>
      import('./offline/offline-unavailable.component').then(c => c.OfflineUnavailableComponent),
  },
  {
    path: 'account',
    canActivate: [onlineOnlyGuard],
    loadChildren: () => import('@abp/ng.account').then(c => c.createRoutes()),
  },
  {
    path: '',
    loadChildren: () => import('./exams/routes').then(m => m.routes),
    canActivate: [onlineOnlyGuard],
  },
  {
    path: '',
    loadChildren: () => import('./question-banks/routes').then(m => m.routes),
    canActivate: [offlineAwareAuthGuard],
  },
  {
    path: '',
    loadChildren: () => import('./my/routes').then(m => m.routes),
    canActivate: [offlineAwareAuthGuard],
  },
  {
    path: 'announcements',
    loadChildren: () => import('./announcements/routes').then(m => m.routes),
    canActivate: [onlineOnlyGuard],
  },
  {
    path: '',
    loadChildren: () => import('./notifications/routes').then(m => m.routes),
    canActivate: [onlineOnlyGuard],
  },
];
