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
  selector: 'app-mistakes-train',
  templateUrl: './train.component.html',
  styleUrls: ['./train.component.css'],
  standalone: true,
  imports: [TrainComponent],
})
export class MistakesTrainComponent implements OnInit {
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
    if (this.questionId) {
      const [questionDetail, trainingResult] = await Promise.all([
        this.practiceData.getQuestionDetail(this.questionId),
        this.practiceData.getTrainings({
          questionBankId: this.questionBankId,
          trainingSource: TrainingSource.Mistake,
        } as GetTrainsInput),
      ]);
      if (questionDetail) {
        this.questionIds = [this.questionId];
      }
      this.trainingRecords = trainingResult.items ?? [];
    } else {
      const getQuestionsInput: GetQuestionsInput = {
        isFavorite: false,
        isMistake: true,
        questionType: this.type,
        content: this.questionContent,
        questionBankId: this.questionBankId,
        knowledgePointId: this.knowledgePointId,
      };
      const [questionIds, trainingResult] = await Promise.all([
        this.practiceData.getQuestionIds(getQuestionsInput),
        this.practiceData.getTrainings({
          questionBankId: this.questionBankId,
          trainingSource: TrainingSource.Mistake,
        } as GetTrainsInput),
      ]);

      this.questionIds = questionIds;
      this.trainingRecords = trainingResult.items ?? [];
    }

    const baseTitle = this.localizationService.instant('::Menu:MyMistake');
    this.trainConfig = {
      trainingSource: TrainingSource.Mistake,
      title: this.knowledgePointName ? `${baseTitle} · ${this.knowledgePointName}` : baseTitle,
      positionKey: buildTrainingPositionKey({
        source: TrainingSource.Mistake,
        questionId: this.questionId,
        type: this.type,
        questionContent: this.questionContent,
      }),
    };
    this.cdr.markForCheck();
  }

  goBack(): void {
    const target = this.returnUrl && this.returnUrl.startsWith('/') ? this.returnUrl : '/my/mistakes';
    this.router.navigateByUrl(target);
  }
}
