import { CoreModule, ListService, LocalizationService, PagedResultDto } from '@abp/ng.core';
import { NgxDatatableModule } from '@swimlane/ngx-datatable';
import {
  NgxDatatableDefaultDirective,
  NgxDatatableListDirective,
  ToasterService,
} from '@abp/ng.theme.shared';
import { ChangeDetectorRef, Component, inject, OnInit } from '@angular/core';
import { OptionService } from '@proxy/controllers';
import { Router } from '@angular/router';
import { FavoriteListDto, GetFavoritesInput } from '@proxy/favorites';
import { AsyncPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { NgSelectComponent } from '@ng-select/ng-select';
import { from } from 'rxjs';
import { PracticeDataService } from '../../offline/practice-data.service';
import { ServerConnectivityService } from '../../offline/server-connectivity.service';

@Component({
  selector: 'app-my-favorites',
  templateUrl: './my-favorites.component.html',
  styleUrls: ['./my-favorites.component.scss'],
  providers: [ListService],
  imports: [
    AsyncPipe,
    CoreModule,
    DatePipe,
    FormsModule,
    NgSelectComponent,
    NgxDatatableModule,
    NgxDatatableDefaultDirective,
    NgxDatatableListDirective,
  ],
})
export class MyFavoritesComponent implements OnInit {
  favorites = { items: [], totalCount: 0 } as PagedResultDto<FavoriteListDto>;
  protected readonly list = inject(ListService<GetFavoritesInput>);
  private localizationService = inject(LocalizationService);
  private readonly practiceData = inject(PracticeDataService);
  private readonly connectivity = inject(ServerConnectivityService);
  private readonly toaster = inject(ToasterService);
  private readonly optionService = inject(OptionService);
  private readonly router = inject(Router);
  private readonly cdr = inject(ChangeDetectorRef);

  readonly isOffline$ = this.connectivity.isOffline$;
  syncingCache = false;

  filters = {
    questionContent: null,
    questionType: null,
  };

  questionTypes: Array<{ value: number; label: string }> = [];

  ngOnInit() {
    this.loadQuestionTypes();

    this.list
      .hookToQuery(query => {
        query.questionContent = this.filters.questionContent || undefined;
        query.questionType = this.filters.questionType ?? undefined;
        return from(this.practiceData.getFavoritesList(query));
      })
      .subscribe(response => {
        this.favorites = response;
        this.cdr.markForCheck();
      });
  }

  loadQuestionTypes() {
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
      this.list.get();
    } catch {
      this.toaster.error('同步离线缓存失败，请检查网络连接');
    } finally {
      this.syncingCache = false;
      this.cdr.markForCheck();
    }
  }

  search() {
    this.list.get();
  }

  clearFilters() {
    this.filters = {
      questionContent: null,
      questionType: null,
    };
    this.list.get();
  }

  startTraining(questionId?: string) {
    const queryParams: Record<string, unknown> = {};

    // 如果传入了 questionId，则只训练该题
    if (questionId) {
      queryParams.questionId = questionId;
    } else {
      // 否则传递当前搜索条件
      if (this.filters.questionContent) {
        queryParams.questionContent = this.filters.questionContent;
      }
      if (this.filters.questionType !== null && this.filters.questionType !== undefined) {
        queryParams.type = this.filters.questionType;
      }
    }

    if (Object.keys(queryParams).length > 0) {
      this.router.navigate(['/my/favorites/train'], { queryParams });
    } else {
      this.router.navigate(['/my/favorites/train']);
    }
  }
}
