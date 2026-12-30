import { LocalizationService } from '@abp/ng.core';
import { ChangeDetectorRef, Component, inject, OnInit } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import {
  QuestionBankDetailDto,
  QuestionBankKnowledgePointNodeDto,
} from '@proxy/question-management/question-banks';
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
  mode = 0;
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
      this.mode = rawMode !== undefined && rawMode !== '' ? +rawMode : 0;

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
        trainingSource: 1,
      } as GetTrainsInput),
    ]);

    const resolvedKpName = await this.resolveKnowledgePointName();
    const title = this.buildTitle(detail.title ?? '', resolvedKpName);

    this.questionBank = detail;
    this.trainConfig = {
      trainingSource: 1,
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
      return this.findNodeName(tree, this.knowledgePointId);
    } catch {
      return undefined;
    }
  }

  private findNodeName(
    nodes: QuestionBankKnowledgePointNodeDto[],
    targetId: string,
  ): string | undefined {
    for (const node of nodes) {
      if (node.id === targetId) {
        return node.name;
      }
      if (node.children?.length) {
        const found = this.findNodeName(node.children, targetId);
        if (found) {
          return found;
        }
      }
    }
    return undefined;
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

  goBack(): void {
    this.router.navigate(['/question-banks/' + this.questionBankId]);
  }
}
