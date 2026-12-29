import { ChangeDetectorRef, Component, inject, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { NgbPaginationModule } from '@ng-bootstrap/ng-bootstrap';
import { NotificationService } from '@proxy/notifications';
import { NotificationListDto } from '@proxy/notifications/models';
import { GetNotificationsInput } from '@proxy/admin/notifications/models';
import { CoreModule } from '@abp/ng.core';
import { NotificationHelper } from '@shared/utils/notification-helper';

@Component({
  selector: 'app-notifications',
  templateUrl: './notifications.component.html',
  imports: [CommonModule, CoreModule, NgbPaginationModule],
  standalone: true,
})
export class NotificationsComponent implements OnInit {
  private notificationService = inject(NotificationService);
  private cdr = inject(ChangeDetectorRef);

  notifications: NotificationListDto[] = [];
  loading = false;
  page = 1;
  totalCount = 0;
  input: GetNotificationsInput = {
    skipCount: 0,
    maxResultCount: 10,
    isRead: false,
  };

  ngOnInit() {
    this.loadNotifications();
  }

  loadNotifications(page: number = 1) {
    this.loading = true;
    this.page = page;
    this.input.skipCount = (page - 1) * this.input.maxResultCount;

    this.notificationService.getList(this.input).subscribe(result => {
      this.notifications = result.items || [];
      this.totalCount = result.totalCount || 0;
      this.loading = false;
      this.cdr.markForCheck();
    });
  }

  onFilterChange(isRead: boolean) {
    if (this.input.isRead === isRead) return;
    this.input.isRead = isRead;
    this.loadNotifications(1);
  }

  onNotificationClick(notification: NotificationListDto) {
    this.markAsRead(notification);
  }

  loadPage(page: number) {
    this.loadNotifications(page);
  }

  markAsRead(notification: NotificationListDto) {
    if (notification.isRead) {
      return;
    }

    this.notificationService.markAsRead(notification.id).subscribe(() => {
      this.notifications = this.notifications.filter(n => n.id !== notification.id);
      this.totalCount--;
      this.cdr.markForCheck();
    });
  }
  markAllAsRead() {
    this.notificationService.markAllAsRead().subscribe(() => {
      this.notifications = [];
      this.totalCount = 0;
      this.cdr.markForCheck();
    });
  }

  getNotificationTitle(type: number): string {
    return NotificationHelper.getNotificationTitle(type);
  }

  getNotificationContent(notification: NotificationListDto): string {
    return NotificationHelper.getNotificationContent(notification);
  }
}
