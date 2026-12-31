import { LocalizationService } from '@abp/ng.core';
import { ChangeDetectorRef, Component, inject, OnInit } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { GetQuestionsInput } from '@proxy/question-management/questions';
import { GetTrainsInput, TrainingListDto } from '@proxy/training-management';
import { TrainComponent, TrainConfig } from '@shared/components/train';
import { PracticeMode, PracticeModeValue } from '../../../offline/offline-db';
import { PracticeDataService } from '../../../offline/practice-data.service';

@Component({
  selector: 'app-my-favorites-train',
  templateUrl: './train.component.html',
  styleUrls: ['./train.component.css'],
  standalone: true,
  imports: [TrainComponent],
})
export class MyFavoritesTrainComponent implements OnInit {
  mode: PracticeModeValue = PracticeMode.Practice;
  type?: number;
  questionId?: string;
  questionContent?: string;
  trainConfig: TrainConfig;
  questionIds: string[] = [];
  trainingRecords: TrainingListDto[] = [];

  private readonly practiceData = inject(PracticeDataService);
  private readonly router = inject(Router);
  private readonly activatedRoute = inject(ActivatedRoute);
  private localizationService = inject(LocalizationService);
  private readonly cdr = inject(ChangeDetectorRef);

  constructor() {
    this.activatedRoute.queryParams.subscribe(queryParams => {
      const rawMode = queryParams['mode'];
      this.mode =
        rawMode !== undefined && rawMode !== '' && +rawMode === PracticeMode.Memorize
          ? PracticeMode.Memorize
          : PracticeMode.Practice;
      this.type = queryParams['type'] ? +queryParams['type'] : undefined;
      this.questionId = queryParams['questionId'];
      this.questionContent = queryParams['questionContent'];
    });
  }

  async ngOnInit(): Promise<void> {
    this.trainConfig = {
      trainingSource: 2,
      title: this.localizationService.instant('::MyFavorite'),
      mode: this.mode,
    };

    const getQuestionsInput: GetQuestionsInput = {
      isFavorite: true,
      questionType: this.type,
    };

    if (this.questionId) {
      getQuestionsInput.questionId = this.questionId;
    }

    if (this.questionContent) {
      getQuestionsInput.content = this.questionContent;
    }

    const [questionIds, trainingResult] = await Promise.all([
      this.practiceData.getQuestionIds(getQuestionsInput),
      this.practiceData.getTrainings({
        trainingSource: 2,
      } as GetTrainsInput),
    ]);

    this.questionIds = questionIds;
    this.trainingRecords = trainingResult.items ?? [];
    this.cdr.markForCheck();
  }

  onModeChange(mode: PracticeModeValue): void {
    this.mode = mode;
    if (this.trainConfig) {
      this.trainConfig = { ...this.trainConfig, mode };
    }
    this.cdr.markForCheck();
    void this.router.navigate([], {
      relativeTo: this.activatedRoute,
      queryParams: { mode },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }

  goBack(): void {
    this.router.navigate(['/my/favorites']);
  }
}
