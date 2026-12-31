import { LocalizationService } from '@abp/ng.core';
import { ChangeDetectorRef, Component, inject, OnInit } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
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
    });
  }

  async ngOnInit(): Promise<void> {
    if (this.questionId) {
      const [questionDetail, trainingResult] = await Promise.all([
        this.practiceData.getQuestionDetail(this.questionId),
        this.practiceData.getTrainings({
          trainingSource: TrainingSource.Mistake,
        } as GetTrainsInput),
      ]);
      if (questionDetail) {
        this.questionIds = [this.questionId];
      }
      this.trainingRecords = trainingResult.items ?? [];
    } else {
      const [mistakesResult, trainingResult] = await Promise.all([
        this.practiceData.getMistakesList({
          questionType: this.type,
          questionContent: this.questionContent,
          maxResultCount: 1000,
        }),
        this.practiceData.getTrainings({
          trainingSource: TrainingSource.Mistake,
        } as GetTrainsInput),
      ]);

      this.questionIds = (mistakesResult.items ?? [])
        .map(m => m.questionId)
        .filter((id): id is string => Boolean(id));
      this.trainingRecords = trainingResult.items ?? [];
    }

    this.trainConfig = {
      trainingSource: TrainingSource.Mistake,
      title: this.localizationService.instant('::Menu:MyMistake'),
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
    this.router.navigate(['/my/mistakes']);
  }
}
