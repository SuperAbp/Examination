import { Component, inject, OnInit } from '@angular/core';
import { Router } from '@angular/router';
import { AuthService } from '@abp/ng.core';
import { ServerConnectivityService } from '../offline/server-connectivity.service';

@Component({
  selector: 'app-home',
  templateUrl: './home.component.html',
  styleUrls: ['./home.component.scss'],
  standalone: true,
})
export class HomeComponent implements OnInit {
  private authService = inject(AuthService);
  private router = inject(Router);
  private connectivity = inject(ServerConnectivityService);

  ngOnInit() {
    if (this.connectivity.isOffline || (typeof navigator !== 'undefined' && !navigator.onLine)) {
      this.router.navigate(['/question-banks']);
      return;
    }
    // 自动跳转到在线考试页面
    this.router.navigate(['/exams']);
  }

  get hasLoggedIn(): boolean {
    return this.authService.isAuthenticated;
  }

  login() {
    this.authService.navigateToLogin();
  }
}
