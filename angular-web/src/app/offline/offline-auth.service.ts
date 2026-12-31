import { AuthService, ConfigStateService } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import { OAuthService } from 'angular-oauth2-oidc';
import { BehaviorSubject, from, switchMap } from 'rxjs';
import { offlineDb, OfflineUserSnapshot } from './offline-db';
import { ServerConnectivityService } from './server-connectivity.service';

const ACTIVE_USER_KEY = 'activeUser';

@Injectable({
  providedIn: 'root',
})
export class OfflineAuthService {
  private readonly authService = inject(AuthService);
  private readonly configState = inject(ConfigStateService);
  private readonly oAuthService = inject(OAuthService, { optional: true });
  private readonly connectivity = inject(ServerConnectivityService);

  private readonly snapshotSubject = new BehaviorSubject<OfflineUserSnapshot | null>(null);
  readonly snapshot$ = this.snapshotSubject.asObservable();

  private initialized = false;

  get currentSnapshot(): OfflineUserSnapshot | null {
    return this.snapshotSubject.value;
  }

  async initialize(): Promise<void> {
    if (this.initialized) {
      return;
    }
    this.initialized = true;

    await this.loadSnapshot();

    // Persist active user snapshot whenever ABP reports an authenticated user
    this.configState.getAll$().subscribe(config => {
      const currentUser = config?.currentUser;
      if (currentUser?.isAuthenticated && currentUser.id) {
        const snapshot: OfflineUserSnapshot = {
          tenantId: config.currentTenant?.id ?? null,
          userId: currentUser.id,
          userName: currentUser.userName,
          name: currentUser.name,
          savedAt: new Date().toISOString(),
        };
        void this.saveSnapshot(snapshot);
      }
    });

    // Clear all local offline caches when user actively logs out online
    const originalLogout = this.authService.logout.bind(this.authService);
    this.authService.logout = ((...args: Parameters<AuthService['logout']>) => {
      if (!this.connectivity.isOffline) {
        return from(this.clearAllOfflineData()).pipe(
          switchMap(() => originalLogout(...args)),
        );
      }
      return originalLogout(...args);
    }) as AuthService['logout'];

    this.oAuthService?.events.subscribe(event => {
      if (event.type === 'logout' && !this.connectivity.isOffline) {
        void this.clearAllOfflineData();
      }
    });
  }

  async loadSnapshot(): Promise<OfflineUserSnapshot | null> {
    try {
      const record = await offlineDb.meta.get(ACTIVE_USER_KEY);
      const snapshot = (record?.value as OfflineUserSnapshot) ?? null;
      this.snapshotSubject.next(snapshot);
      return snapshot;
    } catch {
      this.snapshotSubject.next(null);
      return null;
    }
  }

  async saveSnapshot(snapshot: OfflineUserSnapshot): Promise<void> {
    try {
      await offlineDb.meta.put({
        key: ACTIVE_USER_KEY,
        value: snapshot,
        updatedAt: snapshot.savedAt,
      });
      this.snapshotSubject.next(snapshot);
    } catch {
      // Ignore storage errors
    }
  }

  async hasOfflineSession(): Promise<boolean> {
    const snapshot = this.snapshotSubject.value ?? (await this.loadSnapshot());
    return Boolean(snapshot?.userId);
  }

  async clearAllOfflineData(): Promise<void> {
    this.snapshotSubject.next(null);
    try {
      await offlineDb.transaction(
        'rw',
        [
          offlineDb.meta,
          offlineDb.questionBanks,
          offlineDb.knowledgePoints,
          offlineDb.questions,
          offlineDb.trainings,
          offlineDb.favorites,
          offlineDb.mistakes,
          offlineDb.syncQueue,
        ],
        async () => {
          await Promise.all([
            offlineDb.meta.clear(),
            offlineDb.questionBanks.clear(),
            offlineDb.knowledgePoints.clear(),
            offlineDb.questions.clear(),
            offlineDb.trainings.clear(),
            offlineDb.favorites.clear(),
            offlineDb.mistakes.clear(),
            offlineDb.syncQueue.clear(),
          ]);
        },
      );
    } catch {
      // Ignore storage errors during logout cleanup
    }
  }
}
