import { AuthService } from '@abp/ng.core';
import { AsyncPipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { OfflineSyncService } from './offline-sync.service';
import { ServerConnectivityService } from './server-connectivity.service';

@Component({
  selector: 'app-offline-status-bar',
  standalone: true,
  imports: [AsyncPipe],
  template: `
    @if (
      (isOffline$ | async) ||
      (syncing$ | async) ||
      (needsReauth$ | async) ||
      ((pendingCount$ | async) ?? 0) > 0
    ) {
      <div
        class="offline-status-bar d-flex align-items-center justify-content-between px-3 py-2 small"
        [class.bg-warning]="(isOffline$ | async) || (needsReauth$ | async)"
        [class.text-dark]="(isOffline$ | async) || (needsReauth$ | async)"
        [class.bg-info]="!(isOffline$ | async) && !(needsReauth$ | async)"
        [class.text-white]="!(isOffline$ | async) && !(needsReauth$ | async)"
        role="status"
      >
        <div class="d-flex align-items-center gap-2">
          @if (isOffline$ | async) {
            <i class="fa fa-exclamation-triangle"></i>
            <strong>离线模式</strong>
            <span>仅支持已缓存题库刷题、收藏与错题；在线考试及通知已禁用</span>
          } @else if (syncing$ | async) {
            <i class="fa fa-sync fa-spin"></i>
            <span>正在同步离线刷题记录...</span>
          } @else if (needsReauth$ | async) {
            <i class="fa fa-lock"></i>
            <span>登录状态已失效，请重新登录后同步离线记录</span>
          } @else {
            <i class="fa fa-cloud-upload-alt"></i>
            <span>已恢复在线，有待同步的离线记录</span>
          }

          @if (((pendingCount$ | async) ?? 0) > 0) {
            <span class="badge bg-dark text-white ms-1">
              待同步 {{ pendingCount$ | async }} 条
            </span>
          }
        </div>

        <div class="d-flex align-items-center gap-2">
          @if (isOffline$ | async) {
            <button
              type="button"
              class="btn btn-sm btn-outline-dark py-0 px-2"
              (click)="retryConnect()"
            >
              重试连接
            </button>
          } @else if (needsReauth$ | async) {
            <button
              type="button"
              class="btn btn-sm btn-dark py-0 px-2"
              (click)="relogin()"
            >
              重新登录
            </button>
          } @else if (((pendingCount$ | async) ?? 0) > 0 && !(syncing$ | async)) {
            <button
              type="button"
              class="btn btn-sm btn-light py-0 px-2"
              (click)="syncNow()"
            >
              立即同步
            </button>
          }
        </div>
      </div>
    }
  `,
  styles: [
    `
      .offline-status-bar {
        position: sticky;
        top: 0;
        z-index: 1050;
      }
    `,
  ],
})
export class OfflineStatusBarComponent {
  private readonly connectivity = inject(ServerConnectivityService);
  private readonly syncService = inject(OfflineSyncService);
  private readonly authService = inject(AuthService);

  readonly isOffline$ = this.connectivity.isOffline$;
  readonly pendingCount$ = this.syncService.pendingCount$;
  readonly syncing$ = this.syncService.syncing$;
  readonly needsReauth$ = this.syncService.needsReauthForSync$;

  retryConnect(): void {
    void this.connectivity.checkHealth();
  }

  syncNow(): void {
    void this.syncService.syncNow(true);
  }

  relogin(): void {
    this.authService.navigateToLogin();
  }
}
