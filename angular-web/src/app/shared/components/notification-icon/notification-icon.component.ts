import { AuthService } from '@abp/ng.core';
import { ChangeDetectorRef, Component, inject, OnInit, OnDestroy } from '@angular/core';
import { RouterLink } from '@angular/router';
import { NotificationService } from '@proxy/notifications';
import { Subscription } from 'rxjs';
import { ServerConnectivityService } from '../../../offline/server-connectivity.service';

@Component({
  selector: 'app-notification-icon',
  template: `
    <a routerLink="/notifications" class="nav-link">
      <span class="position-relative">
        <i class="fa fa-bell"></i>
        @if (unreadCount > 0) {
          <span
            class="badge bg-danger position-absolute top-0 start-100 translate-middle"
            style="font-size: .5rem; padding: 0.25rem 0.25rem;"
          >
            {{ unreadCount > 99 ? '99+' : unreadCount }}
          </span>
        }
      </span>
    </a>
  `,
  standalone: true,
  imports: [RouterLink],
})
export class NotificationIconComponent implements OnInit, OnDestroy {
  private notificationService = inject(NotificationService);
  private connectivity = inject(ServerConnectivityService);
  private authService = inject(AuthService);
  private cdr = inject(ChangeDetectorRef);
  private connectivitySub?: Subscription;

  unreadCount = 0;

  ngOnInit(): void {
    this.connectivitySub = this.connectivity.isOffline$.subscribe(isOffline => {
      if (!isOffline) {
        this.loadUnreadCount();
      }
    });
    window.addEventListener('notification-received', this.onNotificationReceived);
  }

  ngOnDestroy(): void {
    this.connectivitySub?.unsubscribe();
    window.removeEventListener('notification-received', this.onNotificationReceived);
  }

  private loadUnreadCount(): void {
    if (this.connectivity.isOffline || !this.authService.isAuthenticated) {
      return;
    }
    this.notificationService.getUnreadCount().subscribe({
      next: count => {
        this.unreadCount = count;
        this.cdr.markForCheck();
      },
      error: () => {
        // Ignore when offline
      },
    });
  }

  private onNotificationReceived = (): void => {
    this.loadUnreadCount();
  };
}
