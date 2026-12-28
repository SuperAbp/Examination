import { Component, DOCUMENT, inject, OnDestroy, OnInit } from '@angular/core';
import { DynamicLayoutComponent } from '@abp/ng.core';
import { LoaderBarComponent, NavItemsService } from '@abp/ng.theme.shared';
import { Subscription } from 'rxjs';
import { OfflineStatusBarComponent } from './offline/offline-status-bar.component';
import { ServerConnectivityService } from './offline/server-connectivity.service';
import { NotificationIconComponent } from './shared/components/notification-icon';
import { NotificationHubService } from './shared/services/notification-hub.service';

@Component({
  selector: 'app-root',
  template: `
    <app-offline-status-bar />
    <abp-loader-bar />
    <abp-dynamic-layout />
  `,
  imports: [OfflineStatusBarComponent, LoaderBarComponent, DynamicLayoutComponent],
})
export class AppComponent implements OnInit, OnDestroy {
  private navItems = inject(NavItemsService);
  private notificationHub = inject(NotificationHubService);
  private connectivity = inject(ServerConnectivityService);
  private document = inject(DOCUMENT);
  private connectivitySub?: Subscription;

  ngOnInit(): void {
    this.navItems.addItems([
      {
        id: 'NotificationIcon',
        order: 99,
        component: NotificationIconComponent,
      },
    ]);

    this.connectivitySub = this.connectivity.isOffline$.subscribe(isOffline => {
      this.document.body.classList.toggle('app-offline-mode', isOffline);
      if (isOffline) {
        this.notificationHub.stopConnection();
      } else {
        this.notificationHub.startConnection();
      }
    });
  }

  ngOnDestroy(): void {
    this.connectivitySub?.unsubscribe();
    this.notificationHub.stopConnection();
  }
}
