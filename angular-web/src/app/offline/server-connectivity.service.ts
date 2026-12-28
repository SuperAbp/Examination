import { EnvironmentService } from '@abp/ng.core';
import { Injectable, OnDestroy, inject } from '@angular/core';
import { BehaviorSubject, Observable, map } from 'rxjs';

@Injectable({
  providedIn: 'root',
})
export class ServerConnectivityService implements OnDestroy {
  private readonly environmentService = inject(EnvironmentService);
  private readonly offlineSubject = new BehaviorSubject<boolean>(
    typeof navigator !== 'undefined' ? !navigator.onLine : false,
  );
  private probeTimer: ReturnType<typeof setInterval> | null = null;
  private isProbing = false;

  readonly isOffline$: Observable<boolean> = this.offlineSubject.asObservable();
  readonly isOnline$: Observable<boolean> = this.isOffline$.pipe(map(offline => !offline));

  get isOffline(): boolean {
    return this.offlineSubject.value;
  }

  private readonly onBrowserOnline = () => {
    void this.checkHealth();
  };

  private readonly onBrowserOffline = () => {
    this.markUnreachable();
  };

  constructor() {
    if (typeof window !== 'undefined') {
      window.addEventListener('online', this.onBrowserOnline);
      window.addEventListener('offline', this.onBrowserOffline);
      this.probeTimer = setInterval(() => {
        if (this.isOffline && navigator.onLine) {
          void this.checkHealth();
        }
      }, 30000);
    }
  }

  ngOnDestroy(): void {
    if (typeof window !== 'undefined') {
      window.removeEventListener('online', this.onBrowserOnline);
      window.removeEventListener('offline', this.onBrowserOffline);
    }
    if (this.probeTimer) {
      clearInterval(this.probeTimer);
      this.probeTimer = null;
    }
  }

  markUnreachable(): void {
    if (!this.offlineSubject.value) {
      this.offlineSubject.next(true);
    }
  }

  markReachable(): void {
    if (this.offlineSubject.value) {
      this.offlineSubject.next(false);
    }
  }

  async checkHealth(): Promise<boolean> {
    if (typeof navigator !== 'undefined' && !navigator.onLine) {
      this.markUnreachable();
      return false;
    }

    if (this.isProbing) {
      return !this.isOffline;
    }

    this.isProbing = true;
    const controller = new AbortController();
    const timer = setTimeout(() => controller.abort(), 4000);

    try {
      const apiBase = (this.environmentService.getApiUrl('Default') || '').replace(/\/+$/, '');
      const healthUrl = `${apiBase}/health`;
      const response = await fetch(healthUrl, {
        method: 'GET',
        cache: 'no-store',
        signal: controller.signal,
      });
      if (response.ok) {
        this.markReachable();
        return true;
      }
      this.markUnreachable();
      return false;
    } catch {
      this.markUnreachable();
      return false;
    } finally {
      clearTimeout(timer);
      this.isProbing = false;
    }
  }
}
