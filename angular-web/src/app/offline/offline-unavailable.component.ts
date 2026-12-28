import { Component, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';

@Component({
  selector: 'app-offline-unavailable',
  standalone: true,
  imports: [RouterLink],
  template: `
    <div class="container py-5">
      <div class="row justify-content-center">
        <div class="col-md-7 col-lg-6">
          <div class="card border-0 shadow-sm text-center p-4">
            <div class="card-body">
              <div class="mb-3 text-warning">
                <i class="fa fa-wifi fa-3x"></i>
              </div>
              <h4 class="card-title mb-3">当前处于离线模式</h4>
              <p class="text-muted mb-4">
                在线考试、我的考试、公告、通知与账号管理仅支持在线使用。
                您当前可以继续离线使用已缓存的题库刷题、我的收藏和我的错题功能。
              </p>
              <div class="d-flex justify-content-center gap-2 flex-wrap">
                <a routerLink="/question-banks" class="btn btn-primary">
                  <i class="fa fa-book me-1"></i>
                  返回题库
                </a>
                <a routerLink="/my/favorites" class="btn btn-outline-secondary">
                  <i class="fa fa-star me-1"></i>
                  我的收藏
                </a>
                <a routerLink="/my/mistakes" class="btn btn-outline-secondary">
                  <i class="fa fa-times-circle me-1"></i>
                  我的错题
                </a>
              </div>
            </div>
          </div>
        </div>
      </div>
    </div>
  `,
})
export class OfflineUnavailableComponent {
  private readonly router = inject(Router);

  goToQuestionBanks(): void {
    void this.router.navigate(['/question-banks']);
  }
}
