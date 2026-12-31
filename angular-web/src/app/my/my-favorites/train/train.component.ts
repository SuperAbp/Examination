import { LocalizationService } from '@abp/ng.core';
import { ChangeDetectorRef, Component, inject, OnInit } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { GetQuestionsInput } from '@proxy/question-management/questions';
import { GetTrainsInput, TrainingListDto } from '@proxy/training-management';
import { TrainComponent, TrainConfig } from '@shared/components/train';
import { buildTrainingPositionKey, TrainingSource } from '../../../offline/offline-db';
import { PracticeDataService } from '../../../offline/practice-data.service';

@Component({
  selector: 'app-my-favorites-train',
  templateUrl: './train.component.html',
  styleUrls: ['./train.component.css'],
  standalone: true,
  imports: [TrainComponent],
})
export class MyFavoritesTrainComponent implements OnInit {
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
      const rawType = queryParams['type'];
      this.type = rawType !== undefined && rawType !== '' ? +rawType : undefined;
      this.questionId = queryParams['questionId'];
      this.questionContent = queryParams['questionContent'];
    });
  }

  async ngOnInit(): Promise<void> {
    this.trainConfig = {
      trainingSource: TrainingSource.Favorite,
      title: this.localizationService.instant('::MyFavorite'),
      positionKey: buildTrainingPositionKey({
        source: TrainingSource.Favorite,
        questionId: this.questionId,
        type: this.type,
        questionContent: this.questionContent,
      }),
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

  goBack(): void {
    this.router.navigate(['/my/favorites']);
  }
}
