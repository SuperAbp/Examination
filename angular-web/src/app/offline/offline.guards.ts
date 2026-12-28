import { AuthService } from '@abp/ng.core';
import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { OfflineAuthService } from './offline-auth.service';
import { ServerConnectivityService } from './server-connectivity.service';

export const offlineAwareAuthGuard: CanActivateFn = async (_route, state) => {
  const authService = inject(AuthService);
  const offlineAuth = inject(OfflineAuthService);
  const connectivity = inject(ServerConnectivityService);

  if (authService.isAuthenticated) {
    return true;
  }

  if (connectivity.isOffline || (typeof navigator !== 'undefined' && !navigator.onLine)) {
    const hasSession = await offlineAuth.hasOfflineSession();
    if (hasSession) {
      return true;
    }
  }

  authService.navigateToLogin({ returnUrl: state.url });
  return false;
};

export const onlineOnlyGuard: CanActivateFn = (_route, state) => {
  const connectivity = inject(ServerConnectivityService);
  const authService = inject(AuthService);
  const router = inject(Router);

  if (connectivity.isOffline || (typeof navigator !== 'undefined' && !navigator.onLine)) {
    return router.createUrlTree(['/offline-unavailable'], {
      queryParams: { from: state.url },
    });
  }

  if (!authService.isAuthenticated && !state.url.startsWith('/account')) {
    authService.navigateToLogin({ returnUrl: state.url });
    return false;
  }

  return true;
};
