import { LocalizationService } from '@abp/ng.core';
import { ChangeDetectorRef, Component, inject, OnInit } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { QuestionBankDetailDto } from '@proxy/question-management/question-banks';
import { GetQuestionsInput } from '@proxy/question-management/questions';
import { GetTrainsInput, TrainingListDto } from '@proxy/training-management';
import { TrainComponent, TrainConfig } from '@shared/components/train';
import { findKnowledgePointName } from '../../offline/knowledge-point-tree.util';
import { PracticeMode, PracticeModeValue, TrainingSource } from '../../offline/offline-db';
import { PracticeDataService } from '../../offline/practice-data.service';

@Component({
  selector: 'app-question-banks-train',
  templateUrl: './train.component.html',
  styleUrls: ['./train.component.scss'],
  standalone: true,
  imports: [TrainComponent],
})
export class QuestionBanksTrainComponent implements OnInit {
  mode: PracticeModeValue = PracticeMode.Practice;
  type?: number;
  knowledgePointId?: string;
  knowledgePointName?: string;
  questionBankId: string;
  questionBank: QuestionBankDetailDto;
  trainConfig: TrainConfig;
  questionIds: string[] = [];
  trainingRecords: TrainingListDto[] = [];

  private readonly practiceData = inject(PracticeDataService);
  private readonly localization = inject(LocalizationService);
  private readonly router = inject(Router);
  private readonly activatedRoute = inject(ActivatedRoute);
  private readonly cdr = inject(ChangeDetectorRef);

  constructor() {
    this.activatedRoute.params.subscribe(params => {
      this.questionBankId = params['id'];
    });
    this.activatedRoute.queryParams.subscribe(queryParams => {
      const rawMode = queryParams['mode'];
      this.mode =
        rawMode !== undefined && rawMode !== '' && +rawMode === PracticeMode.Memorize
          ? PracticeMode.Memorize
          : PracticeMode.Practice;

      const rawType = queryParams['type'];
      this.type = rawType !== undefined && rawType !== '' ? +rawType : undefined;

      this.knowledgePointId = queryParams['knowledgePointId'] || undefined;
      this.knowledgePointName = queryParams['knowledgePointName'] || undefined;
    });
  }

  async ngOnInit(): Promise<void> {
    const [{ detail }, questionIds, trainingResult] = await Promise.all([
      this.practiceData.getQuestionBankDetail(this.questionBankId),
      this.practiceData.getQuestionIds({
        questionBankId: this.questionBankId,
        questionType: this.type,
        knowledgePointId: this.knowledgePointId,
        isFavorite: false,
      } as GetQuestionsInput),
      this.practiceData.getTrainings({
        questionBankId: this.questionBankId,
        trainingSource: TrainingSource.QuestionBank,
      } as GetTrainsInput),
    ]);

    const resolvedKpName = await this.resolveKnowledgePointName();
    const title = this.buildTitle(detail.title ?? '', resolvedKpName);

    this.questionBank = detail;
    this.trainConfig = {
      trainingSource: TrainingSource.QuestionBank,
      title,
      mode: this.mode,
    };
    this.questionIds = questionIds;
    this.trainingRecords = trainingResult.items ?? [];
    this.cdr.markForCheck();
  }

  private async resolveKnowledgePointName(): Promise<string | undefined> {
    if (!this.knowledgePointId) {
      return undefined;
    }
    if (this.knowledgePointName) {
      return this.knowledgePointName;
    }
    try {
      const tree = await this.practiceData.getQuestionBankKnowledgePoints(this.questionBankId);
      return findKnowledgePointName(tree, this.knowledgePointId);
    } catch {
      return undefined;
    }
  }

  private buildTitle(bankTitle: string, knowledgePointName?: string): string {
    if (this.knowledgePointId && knowledgePointName) {
      return `${bankTitle} · ${knowledgePointName}`;
    }
    if (this.type !== undefined) {
      const typeLabel = this.localization.instant(`::QuestionType:${this.type}`);
      return typeLabel ? `${bankTitle} · ${typeLabel}` : bankTitle;
    }
    return bankTitle;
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
    this.router.navigate(['/question-banks/' + this.questionBankId]);
  }
}
