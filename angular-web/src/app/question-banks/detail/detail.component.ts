import { CoreModule } from '@abp/ng.core';
import { ToasterService } from '@abp/ng.theme.shared';
import { AsyncPipe } from '@angular/common';
import { ChangeDetectorRef, Component, inject, OnInit } from '@angular/core';
import { Router, ActivatedRoute } from '@angular/router';
import { QuestionBankDetailDto } from '@proxy/question-management/question-banks';
import { PracticeDataService, QuestionBankCacheStatus } from '../../offline/practice-data.service';
import { ServerConnectivityService } from '../../offline/server-connectivity.service';

@Component({
  selector: 'app-question-banks-detail',
  templateUrl: './detail.component.html',
  styleUrls: ['./detail.component.scss'],
  imports: [AsyncPipe, CoreModule],
})
export class QuestionBanksDetailComponent implements OnInit {
  id: string;
  questionBank: QuestionBankDetailDto;
  questionTypes: number[] = [];
  cacheStatus: QuestionBankCacheStatus = { downloaded: false, hasUpdate: false };
  downloading = false;
  loadError = '';

  private readonly practiceData = inject(PracticeDataService);
  private readonly connectivity = inject(ServerConnectivityService);
  private readonly toaster = inject(ToasterService);
  private readonly router = inject(Router);
  private readonly activatedRoute = inject(ActivatedRoute);
  private readonly cdr = inject(ChangeDetectorRef);

  readonly isOffline$ = this.connectivity.isOffline$;

  constructor() {
    this.activatedRoute.params.subscribe(params => {
      this.id = params['id'];
    });
  }

  async ngOnInit(): Promise<void> {
    try {
      const { detail, questionTypes } = await this.practiceData.getQuestionBankDetail(this.id);
      this.questionBank = detail;
      this.questionTypes = questionTypes;
      await this.refreshCacheStatus();
    } catch (err) {
      this.loadError = err instanceof Error ? err.message : '加载题库失败';
    } finally {
      this.cdr.markForCheck();
    }
  }

  async refreshCacheStatus(): Promise<void> {
    this.cacheStatus = await this.practiceData.getQuestionBankCacheStatus(
      this.id,
      this.questionBank?.contentVersion,
    );
    this.cdr.markForCheck();
  }

  async downloadOrUpdateCache(): Promise<void> {
    if (this.downloading || this.connectivity.isOffline) {
      return;
    }
    this.downloading = true;
    this.cdr.markForCheck();
    try {
      const res = await this.practiceData.downloadQuestionBank(this.id);
      await this.refreshCacheStatus();
      if (res.updated) {
        this.toaster.success(`离线缓存已更新（共 ${res.questionCount} 题）`);
      } else {
        this.toaster.info('当前题库缓存已是最新版本');
      }
    } catch {
      this.toaster.error('下载题库缓存失败');
    } finally {
      this.downloading = false;
      this.cdr.markForCheck();
    }
  }

  async clearCache(): Promise<void> {
    await this.practiceData.clearQuestionBankCache(this.id);
    await this.refreshCacheStatus();
    this.toaster.info('已清除该题库的离线缓存');
    this.cdr.markForCheck();
  }

  goBack(): void {
    this.router.navigate(['/question-banks']);
  }

  start(mode: number, type?: number): void {
    this.router.navigate([`/question-banks/${this.id}/train`], {
      queryParams: { mode, type },
    });
  }
}
