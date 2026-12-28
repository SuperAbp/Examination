import {
  HttpErrorResponse,
  HttpEvent,
  HttpHandlerFn,
  HttpInterceptorFn,
  HttpRequest,
  HttpResponse,
} from '@angular/common/http';
import { inject } from '@angular/core';
import { Observable, catchError, from, of, switchMap, tap, throwError } from 'rxjs';
import { offlineDb, OfflineUserSnapshot } from './offline-db';
import { ServerConnectivityService } from './server-connectivity.service';

const APP_CONFIG_KEY = 'abpAppConfig';
const APP_LOCALIZATION_LATEST_KEY = 'abpAppLocalization:latest';
const ENV_CONFIG_KEY = 'envConfig';

function isUnreachableError(err: unknown): boolean {
  if (err instanceof HttpErrorResponse) {
    return err.status === 0 || err.status === 502 || err.status === 503 || err.status === 504;
  }
  return (err as { name?: string })?.name === 'TimeoutError';
}

function getBootstrapCacheKey(req: HttpRequest<unknown>): string | null {
  if (req.method !== 'GET') {
    return null;
  }
  if (req.url.includes('/api/abp/application-configuration')) {
    return APP_CONFIG_KEY;
  }
  if (req.url.includes('/api/abp/application-localization')) {
    const culture = req.params.get('CultureName') || 'default';
    return `abpAppLocalization:${culture}`;
  }
  if (req.url.includes('/getEnvConfig') || req.url.includes('/dynamic-env.json')) {
    return ENV_CONFIG_KEY;
  }
  return null;
}

async function saveBootstrapCache(key: string, body: unknown): Promise<void> {
  const now = new Date().toISOString();
  try {
    await offlineDb.meta.put({ key, value: body, updatedAt: now });
    if (key.startsWith('abpAppLocalization:')) {
      await offlineDb.meta.put({ key: APP_LOCALIZATION_LATEST_KEY, value: body, updatedAt: now });
    }
    if (key === APP_CONFIG_KEY && body && typeof body === 'object') {
      const config = body as {
        currentUser?: { isAuthenticated?: boolean; id?: string; userName?: string; name?: string };
        currentTenant?: { id?: string | null };
      };
      if (config.currentUser?.isAuthenticated && config.currentUser.id) {
        const snapshot: OfflineUserSnapshot = {
          tenantId: config.currentTenant?.id ?? null,
          userId: config.currentUser.id,
          userName: config.currentUser.userName,
          name: config.currentUser.name,
          savedAt: now,
        };
        await offlineDb.meta.put({ key: 'activeUser', value: snapshot, updatedAt: now });
      }
    }
  } catch {
    // Ignore IndexedDB write failures during bootstrap
  }
}

async function readBootstrapCache(key: string): Promise<unknown | null> {
  try {
    const record = await offlineDb.meta.get(key);
    if (record?.value !== undefined) {
      return record.value;
    }
    if (key.startsWith('abpAppLocalization:')) {
      const latest = await offlineDb.meta.get(APP_LOCALIZATION_LATEST_KEY);
      return latest?.value ?? null;
    }
    return null;
  } catch {
    return null;
  }
}

export const abpOfflineBootstrapInterceptor: HttpInterceptorFn = (
  req: HttpRequest<unknown>,
  next: HttpHandlerFn,
): Observable<HttpEvent<unknown>> => {
  const connectivity = inject(ServerConnectivityService);
  const cacheKey = getBootstrapCacheKey(req);

  if (cacheKey && typeof navigator !== 'undefined' && !navigator.onLine) {
    connectivity.markUnreachable();
    return from(readBootstrapCache(cacheKey)).pipe(
      switchMap(cached => {
        if (cached !== null) {
          return of(new HttpResponse({ status: 200, body: cached, url: req.url }));
        }
        return next(req);
      }),
    );
  }

  return next(req).pipe(
    tap(event => {
      if (event instanceof HttpResponse) {
        if (req.url.includes('/api/')) {
          connectivity.markReachable();
        }
        if (cacheKey && event.body) {
          void saveBootstrapCache(cacheKey, event.body);
        }
      }
    }),
    catchError(err => {
      if (isUnreachableError(err)) {
        connectivity.markUnreachable();
        if (cacheKey) {
          return from(readBootstrapCache(cacheKey)).pipe(
            switchMap(cached => {
              if (cached !== null) {
                return of(new HttpResponse({ status: 200, body: cached, url: req.url }));
              }
              return throwError(() => err);
            }),
          );
        }
      }
      return throwError(() => err);
    }),
  );
};
