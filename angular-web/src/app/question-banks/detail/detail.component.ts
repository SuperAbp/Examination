import { CoreModule } from '@abp/ng.core';
import { ToasterService } from '@abp/ng.theme.shared';
import { AsyncPipe, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectorRef, Component, DestroyRef, inject, OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import {
  QuestionBankDetailDto,
  QuestionBankKnowledgePointNodeDto,
} from '@proxy/question-management/question-banks';
import { PracticeDataService, QuestionBankCacheStatus } from '../../offline/practice-data.service';
import { ServerConnectivityService } from '../../offline/server-connectivity.service';

@Component({
  selector: 'app-question-banks-detail',
  templateUrl: './detail.component.html',
  styleUrls: ['./detail.component.scss'],
  imports: [AsyncPipe, NgTemplateOutlet, CoreModule],
})
export class QuestionBanksDetailComponent implements OnInit {
  id: string;
  questionBank: QuestionBankDetailDto;
  questionTypes: number[] = [];
  knowledgePoints: QuestionBankKnowledgePointNodeDto[] = [];
  expandedKnowledgePointIds = new Set<string>();
  favoriteCount = 0;
  mistakeCount = 0;
  cacheStatus: QuestionBankCacheStatus = { downloaded: false, hasUpdate: false };
  downloading = false;
  loadError = '';

  private readonly practiceData = inject(PracticeDataService);
  private readonly connectivity = inject(ServerConnectivityService);
  private readonly toaster = inject(ToasterService);
  private readonly router = inject(Router);
  private readonly activatedRoute = inject(ActivatedRoute);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly destroyRef = inject(DestroyRef);

  readonly isOffline$ = this.connectivity.isOffline$;

  constructor() {
    this.activatedRoute.params.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      this.id = params['id'];
    });
    this.practiceData.bankCacheUpdated$
      ?.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(updatedBankId => {
        if (updatedBankId === this.id) {
          void this.refreshCacheStatus();
        }
      });
  }

  async ngOnInit(): Promise<void> {
    try {
      const [{ detail, questionTypes }, knowledgePoints, favoriteCount, mistakeCount] =
        await Promise.all([
          this.practiceData.getQuestionBankDetail(this.id),
          this.practiceData.getQuestionBankKnowledgePoints(this.id),
          this.practiceData.getFavoriteCount(this.id).catch(() => 0),
          this.practiceData.getMistakeCount(this.id).catch(() => 0),
        ]);
      this.questionBank = detail;
      this.questionTypes = questionTypes;
      this.favoriteCount = favoriteCount;
      this.mistakeCount = mistakeCount;
      this.setKnowledgePoints(knowledgePoints);
      await this.refreshCacheStatus();
    } catch (err) {
      this.loadError = err instanceof Error ? err.message : '加载题库失败';
    } finally {
      this.cdr.markForCheck();
    }
  }

  private setKnowledgePoints(nodes: QuestionBankKnowledgePointNodeDto[]): void {
    this.knowledgePoints = nodes ?? [];
    this.expandedKnowledgePointIds = new Set();
  }

  toggleKnowledgePoint(id: string): void {
    if (this.expandedKnowledgePointIds.has(id)) {
      this.expandedKnowledgePointIds.delete(id);
    } else {
      this.expandedKnowledgePointIds.add(id);
    }
    this.cdr.markForCheck();
  }

  isKnowledgePointExpanded(id: string): boolean {
    return this.expandedKnowledgePointIds.has(id);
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
      if (res.updated) {
        const knowledgePoints = await this.practiceData.getQuestionBankKnowledgePoints(this.id);
        this.setKnowledgePoints(knowledgePoints);
      }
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

  startFull(): void {
    this.router.navigate([`/question-banks/${this.id}/train`]);
  }

  startByType(type: number): void {
    this.router.navigate([`/question-banks/${this.id}/train`], {
      queryParams: { type },
    });
  }

  startByKnowledgePoint(node: QuestionBankKnowledgePointNodeDto): void {
    if (!node || node.questionCount <= 0) {
      return;
    }
    this.router.navigate([`/question-banks/${this.id}/train`], {
      queryParams: {
        knowledgePointId: node.id,
        knowledgePointName: node.name,
      },
    });
  }

  openBankFavorites(): void {
    if (this.favoriteCount <= 0) {
      return;
    }
    this.router.navigate([`/question-banks/${this.id}/favorites`]);
  }

  openBankMistakes(): void {
    if (this.mistakeCount <= 0) {
      return;
    }
    this.router.navigate([`/question-banks/${this.id}/mistakes`]);
  }
}
