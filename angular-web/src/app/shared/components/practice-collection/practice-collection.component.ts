import { CoreModule, ListService, LocalizationService, PagedResultDto } from '@abp/ng.core';
import {
  NgxDatatableDefaultDirective,
  NgxDatatableListDirective,
  ToasterService,
} from '@abp/ng.theme.shared';
import { AsyncPipe, DatePipe, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectorRef, Component, inject, Input, OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { NgSelectComponent } from '@ng-select/ng-select';
import { OptionService } from '@proxy/controllers';
import { FavoriteListDto, GetFavoritesInput } from '@proxy/favorites/models';
import { GetMistakesInput, MistakeListDto } from '@proxy/mistakes/models';
import {
  PracticeQuestionBankSummaryDto,
  QuestionBankKnowledgePointNodeDto,
} from '@proxy/question-management/question-banks/models';
import { NgxDatatableModule } from '@swimlane/ngx-datatable';
import { from } from 'rxjs';
import {
  findKnowledgePointName,
  flattenKnowledgePointSelectOptions,
  KnowledgePointSelectOption,
} from '../../../offline/knowledge-point-tree.util';
import { PracticeDataService } from '../../../offline/practice-data.service';
import { ServerConnectivityService } from '../../../offline/server-connectivity.service';

export type PracticeCollectionMode = 'favorites' | 'mistakes';

export interface PracticeCollectionRow {
  id?: string;
  questionId?: string;
  questionBankId?: string;
  questionBankTitle?: string;
  questionContent: string;
  questionType: number;
  knowledgePoints?: string[];
  errorCount?: number;
  creationTime?: string | Date;
}

@Component({
  selector: 'app-practice-collection',
  templateUrl: './practice-collection.component.html',
  styleUrls: ['./practice-collection.component.scss'],
  providers: [ListService],
  imports: [
    AsyncPipe,
    CoreModule,
    DatePipe,
    FormsModule,
    NgSelectComponent,
    NgTemplateOutlet,
    NgxDatatableModule,
    NgxDatatableDefaultDirective,
    NgxDatatableListDirective,
  ],
})
export class PracticeCollectionComponent implements OnInit {
  @Input() mode: PracticeCollectionMode = 'favorites';

  rows = { items: [], totalCount: 0 } as PagedResultDto<PracticeCollectionRow>;
  protected readonly list = inject(ListService<GetFavoritesInput & GetMistakesInput>);
  private readonly localizationService = inject(LocalizationService);
  private readonly practiceData = inject(PracticeDataService);
  private readonly connectivity = inject(ServerConnectivityService);
  private readonly toaster = inject(ToasterService);
  private readonly optionService = inject(OptionService);
  private readonly router = inject(Router);
  private readonly activatedRoute = inject(ActivatedRoute);
  private readonly cdr = inject(ChangeDetectorRef);

  readonly isOffline$ = this.connectivity.isOffline$;
  syncingCache = false;

  isBankScopedRoute = false;
  selectedQuestionBankId?: string;
  bankTitle = '';
  questionBanks: PracticeQuestionBankSummaryDto[] = [];
  knowledgePoints: QuestionBankKnowledgePointNodeDto[] = [];
  knowledgePointOptions: KnowledgePointSelectOption[] = [];
  expandedKnowledgePointIds = new Set<string>();

  filters: {
    questionContent: string | null;
    questionType: number | null;
    knowledgePointId: string | null;
  } = {
    questionContent: null,
    questionType: null,
    knowledgePointId: null,
  };

  questionTypes: Array<{ value: number; label: string }> = [];

  get totalAllCount(): number {
    return this.questionBanks.reduce((sum, b) => sum + b.questionCount, 0);
  }

  get titleLocalizationKey(): string {
    return this.mode === 'favorites' ? '::Menu:MyFavorite' : '::Menu:MyMistake';
  }

  get trainRoute(): string {
    return this.mode === 'favorites' ? '/my/favorites/train' : '/my/mistakes/train';
  }

  get currentReturnUrl(): string {
    if (this.isBankScopedRoute && this.selectedQuestionBankId) {
      return `/question-banks/${this.selectedQuestionBankId}/${this.mode}`;
    }
    return this.mode === 'favorites' ? '/my/favorites' : '/my/mistakes';
  }

  async ngOnInit(): Promise<void> {
    this.loadQuestionTypes();

    const routeBankId = this.activatedRoute.snapshot.params['id'] as string | undefined;
    const queryBankId = this.activatedRoute.snapshot.queryParams['questionBankId'] as
      | string
      | undefined;

    if (routeBankId) {
      this.isBankScopedRoute = true;
      this.selectedQuestionBankId = routeBankId;
      await Promise.all([
        this.loadScopedBankTitle(routeBankId),
        this.loadKnowledgePoints(routeBankId),
      ]);
    } else {
      await this.loadQuestionBanks();
      if (queryBankId && this.questionBanks.some(b => b.id === queryBankId)) {
        this.selectedQuestionBankId = queryBankId;
        await this.loadKnowledgePoints(queryBankId);
      }
    }

    this.list
      .hookToQuery(query => {
        query.questionContent = this.filters.questionContent || undefined;
        query.questionType = this.filters.questionType ?? undefined;
        query.questionBankId = this.selectedQuestionBankId || undefined;
        query.knowledgePointId = this.filters.knowledgePointId || undefined;
        const req: Promise<PagedResultDto<PracticeCollectionRow>> =
          this.mode === 'favorites'
            ? (this.practiceData.getFavoritesList(query) as Promise<
                PagedResultDto<PracticeCollectionRow>
              >)
            : (this.practiceData.getMistakesList(query) as Promise<
                PagedResultDto<PracticeCollectionRow>
              >);
        return from(req);
      })
      .subscribe(response => {
        this.rows = response as PagedResultDto<PracticeCollectionRow>;
        this.cdr.markForCheck();
      });

    this.cdr.markForCheck();
  }

  private async loadScopedBankTitle(bankId: string): Promise<void> {
    try {
      const { detail } = await this.practiceData.getQuestionBankDetail(bankId);
      this.bankTitle = detail.title ?? '';
    } catch {
      this.bankTitle = '';
    }
  }

  private async loadQuestionBanks(): Promise<void> {
    this.questionBanks =
      this.mode === 'favorites'
        ? await this.practiceData.getFavoriteQuestionBanks()
        : await this.practiceData.getMistakeQuestionBanks();
  }

  private async loadKnowledgePoints(bankId?: string): Promise<void> {
    if (!bankId) {
      this.knowledgePoints = [];
      this.knowledgePointOptions = [];
      this.expandedKnowledgePointIds = new Set();
      return;
    }

    const tree =
      this.mode === 'favorites'
        ? await this.practiceData.getFavoriteKnowledgePoints(bankId)
        : await this.practiceData.getMistakeKnowledgePoints(bankId);
    this.knowledgePoints = tree ?? [];
    this.knowledgePointOptions = flattenKnowledgePointSelectOptions(this.knowledgePoints);
    this.expandedKnowledgePointIds = new Set();
  }

  async selectQuestionBank(bankId?: string): Promise<void> {
    if (this.selectedQuestionBankId === bankId) {
      return;
    }
    this.selectedQuestionBankId = bankId;
    this.filters.knowledgePointId = null;
    await this.loadKnowledgePoints(bankId);
    this.list.get();
    this.cdr.markForCheck();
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

  loadQuestionTypes(): void {
    const fallbackTypes = [0, 1, 2, 3].map(value => ({
      value,
      label: this.localizationService.instant('::QuestionType:' + value),
    }));
    if (this.connectivity.isOffline) {
      this.questionTypes = fallbackTypes;
      return;
    }
    this.optionService.getQuestionTypes().subscribe({
      next: types => {
        this.questionTypes = Object.entries(types).map(([value]) => ({
          value: Number(value),
          label: this.localizationService.instant('::QuestionType:' + value),
        }));
        this.cdr.markForCheck();
      },
      error: () => {
        this.questionTypes = fallbackTypes;
        this.cdr.markForCheck();
      },
    });
  }

  async syncOfflineCache(): Promise<void> {
    if (this.syncingCache || this.connectivity.isOffline) {
      return;
    }
    this.syncingCache = true;
    this.cdr.markForCheck();
    try {
      const res = await this.practiceData.syncUserPracticePackage();
      this.toaster.success(
        `离线缓存已同步（收藏 ${res.favoritesCount} 题，错题 ${res.mistakesCount} 题）`,
      );
      if (!this.isBankScopedRoute) {
        await this.loadQuestionBanks();
      }
      if (this.selectedQuestionBankId) {
        await this.loadKnowledgePoints(this.selectedQuestionBankId);
      }
      this.list.get();
    } catch {
      this.toaster.error('同步离线缓存失败，请检查网络连接');
    } finally {
      this.syncingCache = false;
      this.cdr.markForCheck();
    }
  }

  search(): void {
    this.list.get();
  }

  clearFilters(): void {
    this.filters = {
      questionContent: null,
      questionType: null,
      knowledgePointId: null,
    };
    this.list.get();
  }

  goBackToBank(): void {
    if (this.selectedQuestionBankId) {
      this.router.navigate([`/question-banks/${this.selectedQuestionBankId}`]);
    }
  }

  startByKnowledgePoint(node: QuestionBankKnowledgePointNodeDto): void {
    if (!node || node.questionCount <= 0 || !this.selectedQuestionBankId) {
      return;
    }
    this.router.navigate([this.trainRoute], {
      queryParams: {
        questionBankId: this.selectedQuestionBankId,
        knowledgePointId: node.id,
        knowledgePointName: node.name,
        returnUrl: this.currentReturnUrl,
      },
    });
  }

  startTraining(questionId?: string): void {
    const queryParams: Record<string, unknown> = {
      returnUrl: this.currentReturnUrl,
    };

    if (questionId) {
      queryParams['questionId'] = questionId;
    } else {
      if (this.selectedQuestionBankId) {
        queryParams['questionBankId'] = this.selectedQuestionBankId;
      }
      if (this.filters.knowledgePointId) {
        queryParams['knowledgePointId'] = this.filters.knowledgePointId;
        const kpName = findKnowledgePointName(this.knowledgePoints, this.filters.knowledgePointId);
        if (kpName) {
          queryParams['knowledgePointName'] = kpName;
        }
      }
      if (this.filters.questionContent) {
        queryParams['questionContent'] = this.filters.questionContent;
      }
      if (this.filters.questionType !== null && this.filters.questionType !== undefined) {
        queryParams['type'] = this.filters.questionType;
      }
    }

    this.router.navigate([this.trainRoute], { queryParams });
  }
}
