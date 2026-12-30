import { CoreModule, ListService, PagedResultDto } from '@abp/ng.core';
import { AsyncPipe } from '@angular/common';
import { ChangeDetectorRef, Component, inject, OnInit } from '@angular/core';
import { Router } from '@angular/router';
import { NgxDatatableModule } from '@swimlane/ngx-datatable';
import {
  NgxDatatableDefaultDirective,
  NgxDatatableListDirective,
  ToasterService,
} from '@abp/ng.theme.shared';
import { FormsModule } from '@angular/forms';
import {
  QuestionBankListDto,
  GetQuestionBanksInput,
} from '@proxy/question-management/question-banks';
import { from } from 'rxjs';
import { needsPackageSchemaUpgrade, OfflineQuestionBankRecord } from '../offline/offline-db';
import { PracticeDataService } from '../offline/practice-data.service';
import { ServerConnectivityService } from '../offline/server-connectivity.service';

@Component({
  selector: 'app-question-banks',
  templateUrl: './question-banks.component.html',
  providers: [ListService],
  imports: [
    AsyncPipe,
    CoreModule,
    FormsModule,
    NgxDatatableModule,
    NgxDatatableDefaultDirective,
    NgxDatatableListDirective,
  ],
})
export class QuestionBanksComponent implements OnInit {
  questionBanks = { items: [], totalCount: 0 } as PagedResultDto<QuestionBankListDto>;
  protected readonly list = inject(ListService<GetQuestionBanksInput>);
  private readonly practiceData = inject(PracticeDataService);
  private readonly connectivity = inject(ServerConnectivityService);
  private readonly toaster = inject(ToasterService);
  private readonly router = inject(Router);
  private readonly cdr = inject(ChangeDetectorRef);

  readonly isOffline$ = this.connectivity.isOffline$;
  cacheMap = new Map<string, OfflineQuestionBankRecord>();
  downloadingIds = new Set<string>();
  downloadingAll = false;
  downloadAllProgress = '';

  filters: Partial<GetQuestionBanksInput> = {
    title: undefined,
  };

  ngOnInit() {
    void this.refreshCacheMap();
    this.list
      .hookToQuery(query => {
        query.title = this.filters.title;
        return from(this.practiceData.getQuestionBanks(query));
      })
      .subscribe(response => {
        this.questionBanks = response;
        this.cdr.markForCheck();
        void this.refreshCacheMap();
      });
  }

  async refreshCacheMap(): Promise<void> {
    this.cacheMap = await this.practiceData.getQuestionBankCacheMap();
    this.cdr.markForCheck();
  }

  isCached(bankId: string): boolean {
    return Boolean(this.cacheMap.get(bankId)?.downloaded);
  }

  hasUpdate(row: QuestionBankListDto): boolean {
    const cached = row.id ? this.cacheMap.get(row.id) : undefined;
    if (!cached?.downloaded) {
      return false;
    }
    return (
      needsPackageSchemaUpgrade(cached) ||
      (row.contentVersion ?? 1) > (cached.contentVersion ?? 0)
    );
  }

  async downloadBank(row: QuestionBankListDto): Promise<void> {
    if (!row.id || this.downloadingIds.has(row.id) || this.connectivity.isOffline) {
      return;
    }
    this.downloadingIds.add(row.id);
    try {
      const res = await this.practiceData.downloadQuestionBank(row.id);
      await this.refreshCacheMap();
      if (res.updated) {
        this.toaster.success(`已缓存「${row.title}」（共 ${res.questionCount} 题）`);
      } else {
        this.toaster.info(`「${row.title}」已是最新缓存`);
      }
    } catch {
      this.toaster.error('下载题库缓存失败，请检查网络连接');
    } finally {
      this.downloadingIds.delete(row.id);
      this.cdr.markForCheck();
    }
  }

  async downloadAll(): Promise<void> {
    if (this.downloadingAll || this.connectivity.isOffline) {
      return;
    }
    this.downloadingAll = true;
    this.downloadAllProgress = '准备中...';
    this.cdr.markForCheck();
    try {
      const res = await this.practiceData.downloadAllQuestionBanks((done, total) => {
        this.downloadAllProgress = `${done}/${total}`;
        this.cdr.markForCheck();
      });
      await this.refreshCacheMap();
      this.toaster.success(`已完成全部题库缓存（共 ${res.total} 个，更新 ${res.updated} 个）`);
    } catch {
      this.toaster.error('批量缓存题库失败，请稍后重试');
    } finally {
      this.downloadingAll = false;
      this.downloadAllProgress = '';
      this.cdr.markForCheck();
    }
  }

  search() {
    this.list.get();
  }

  clearFilters() {
    this.filters = {
      title: undefined,
    };
    this.search();
  }

  goDetail(id: string) {
    this.router.navigate([`/question-banks/${id}`]);
  }
}
