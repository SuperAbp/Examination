import { LocalizationService } from '@abp/ng.core';
import { ChangeDetectorRef, Component, inject, OnInit } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { GetQuestionsInput } from '@proxy/question-management/questions';
import { GetTrainsInput, TrainingListDto } from '@proxy/training-management';
import { TrainComponent, TrainConfig } from '@shared/components/train';
import {
  buildTrainingPositionKey,
  parseOptionalIntParam,
  TrainingSource,
} from '../../../offline/offline-db';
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
  questionBankId?: string;
  knowledgePointId?: string;
  knowledgePointName?: string;
  returnUrl?: string;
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
      this.type = parseOptionalIntParam(queryParams['type']);
      this.questionId = queryParams['questionId'];
      this.questionContent = queryParams['questionContent'];
      this.questionBankId = queryParams['questionBankId'];
      this.knowledgePointId = queryParams['knowledgePointId'];
      this.knowledgePointName = queryParams['knowledgePointName'];
      this.returnUrl = queryParams['returnUrl'];
    });
  }

  async ngOnInit(): Promise<void> {
    const getQuestionsInput: GetQuestionsInput = {
      isFavorite: true,
      questionType: this.type,
      questionId: this.questionId,
      content: this.questionContent,
      questionBankId: this.questionBankId,
      knowledgePointId: this.knowledgePointId,
    };

    const [questionIds, trainingResult] = await Promise.all([
      this.practiceData.getQuestionIds(getQuestionsInput),
      this.practiceData.getTrainings({
        questionBankId: this.questionBankId,
        trainingSource: TrainingSource.Favorite,
      } as GetTrainsInput),
    ]);

    const baseTitle = this.localizationService.instant('::MyFavorite');
    this.trainConfig = {
      trainingSource: TrainingSource.Favorite,
      title: this.knowledgePointName ? `${baseTitle} · ${this.knowledgePointName}` : baseTitle,
      positionKey: buildTrainingPositionKey({
        source: TrainingSource.Favorite,
        questionId: this.questionId,
        type: this.type,
        questionContent: this.questionContent,
      }),
    };
    this.questionIds = questionIds;
    this.trainingRecords = trainingResult.items ?? [];
    this.cdr.markForCheck();
  }

  goBack(): void {
    const target = this.returnUrl && this.returnUrl.startsWith('/') ? this.returnUrl : '/my/favorites';
    this.router.navigateByUrl(target);
  }
}
