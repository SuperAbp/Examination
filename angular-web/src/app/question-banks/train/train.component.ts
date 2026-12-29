import { ChangeDetectorRef, Component, inject, OnInit } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { QuestionBankDetailDto } from '@proxy/question-management/question-banks';
import { GetQuestionsInput } from '@proxy/question-management/questions';
import { GetTrainsInput, TrainingListDto } from '@proxy/training-management';
import { TrainComponent, TrainConfig } from '@shared/components/train';
import { PracticeDataService } from '../../offline/practice-data.service';

@Component({
  selector: 'app-question-banks-train',
  templateUrl: './train.component.html',
  styleUrls: ['./train.component.scss'],
  standalone: true,
  imports: [TrainComponent],
})
export class QuestionBanksTrainComponent implements OnInit {
  mode: number;
  type?: number;
  questionBankId: string;
  questionBank: QuestionBankDetailDto;
  trainConfig: TrainConfig;
  questionIds: string[] = [];
  trainingRecords: TrainingListDto[] = [];

  private readonly practiceData = inject(PracticeDataService);
  private readonly router = inject(Router);
  private readonly activatedRoute = inject(ActivatedRoute);
  private readonly cdr = inject(ChangeDetectorRef);

  constructor() {
    this.activatedRoute.params.subscribe(params => {
      this.questionBankId = params['id'];
    });
    this.activatedRoute.queryParams.subscribe(queryParams => {
      this.mode = +queryParams['mode'];
      this.type = queryParams['type'] ? +queryParams['type'] : undefined;
    });
  }

  async ngOnInit(): Promise<void> {
    const [{ detail }, questionIds, trainingResult] = await Promise.all([
      this.practiceData.getQuestionBankDetail(this.questionBankId),
      this.practiceData.getQuestionIds({
        questionBankId: this.questionBankId,
        questionType: this.type,
        isFavorite: false,
      } as GetQuestionsInput),
      this.practiceData.getTrainings({
        questionBankId: this.questionBankId,
        trainingSource: 1,
      } as GetTrainsInput),
    ]);

    this.questionBank = detail;
    this.trainConfig = {
      trainingSource: 1,
      title: detail.title,
      mode: this.mode,
    };
    this.questionIds = questionIds;
    this.trainingRecords = trainingResult.items ?? [];
    this.cdr.markForCheck();
  }

  goBack(): void {
    this.router.navigate(['/question-banks/' + this.questionBankId]);
  }
}
