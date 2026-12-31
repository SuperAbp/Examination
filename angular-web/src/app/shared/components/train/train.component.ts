import { CoreModule } from '@abp/ng.core';
import {
  ChangeDetectorRef,
  Component,
  EventEmitter,
  inject,
  Input,
  OnChanges,
  Output,
  SimpleChanges,
  TemplateRef,
} from '@angular/core';

import { NgbOffcanvas } from '@ng-bootstrap/ng-bootstrap';
import { ToasterService } from '@abp/ng.theme.shared';
import { QuestionDetailDto } from '@proxy/question-management/questions';
import { TrainingListDto } from '@proxy/training-management';
import { QuestionNumberComponent } from '@shared/components/question-number/question-number.component';
import { SingleChoiceComponent } from '@shared/components/single-choice/single-choice.component';
import { MultipleChoiceComponent } from '@shared/components/multiple-choice/multiple-choice.component';
import { FillBlankComponent } from '@shared/components/fill-blank/fill-blank.component';
import { AnswerSubmission } from '@shared/components/choice-answer';
import { parseTimestampMs, PracticeMode, PracticeModeValue } from '../../../offline/offline-db';
import { PracticeDataService } from '../../../offline/practice-data.service';

export interface TrainConfig {
  // 标题（显示在卡片头部）
  title: string;
  // 模式：1=背题模式, 0=练题模式
  mode: PracticeModeValue;
  // 训练来源：1=题库, 2=收藏夹, 3=错题本
  trainingSource: number;
}

@Component({
  selector: 'app-train',
  templateUrl: './train.component.html',
  styleUrls: ['./train.component.scss'],
  standalone: true,
  imports: [
    CoreModule,
    QuestionNumberComponent,
    SingleChoiceComponent,
    MultipleChoiceComponent,
    FillBlankComponent,
  ],
})
export class TrainComponent implements OnChanges {
  private _config!: TrainConfig;

  @Input()
  set config(value: TrainConfig) {
    this._config = value;
    if (value) {
      this.currentMode =
        value.mode === PracticeMode.Memorize ? PracticeMode.Memorize : PracticeMode.Practice;
      if (this.selectedQuestionId) {
        this.showAnalysis = this.shouldShowAnalysis(this.selectedQuestionId);
      }
      this.rebuildActiveQuestionStatusSets();
    }
  }
  get config(): TrainConfig {
    return this._config;
  }

  @Input() questionIds: string[] = [];
  @Input() trainingRecords: TrainingListDto[] = [];
  @Output() backClick = new EventEmitter<void>();
  @Output() modeChange = new EventEmitter<PracticeModeValue>();

  readonly PracticeMode = PracticeMode;
  currentMode: PracticeModeValue = PracticeMode.Practice;

  selectedQuestion: QuestionDetailDto;
  selectedQuestionId: string;
  showAnalysis = false;
  answerMap: Map<string, { answers: Set<string>; submitted: boolean; right?: boolean }> = new Map();
  isFavorited = false;
  correctQuestionIds: Set<string> = new Set();
  incorrectQuestionIds: Set<string> = new Set();
  private activeCorrectQuestionIds: Set<string> = new Set();
  private activeIncorrectQuestionIds: Set<string> = new Set();
  private readonly emptyAnswerSet = new Set<string>();
  trainingRecordIds: Map<string, string> = new Map();

  private readonly practiceData = inject(PracticeDataService);
  private readonly toaster = inject(ToasterService);
  private readonly offcanvasService = inject(NgbOffcanvas);
  private readonly cdr = inject(ChangeDetectorRef);

  openQuestionNumberOffcanvas(content: TemplateRef<any>) {
    this.offcanvasService.open(content, {
      position: 'bottom',
      panelClass: 'question-number-offcanvas',
    });
  }

  getCurrentQuestionIndex(): number {
    return this.questionIds.indexOf(this.selectedQuestionId) + 1;
  }

  getTotalQuestions(): number {
    return this.questionIds.length;
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['trainingRecords'] && this.trainingRecords) {
      this.initializeTrainingRecords();
    }

    if (changes['questionIds']) {
      this.initializeQuestions();
    }

    if (changes['trainingRecords'] || changes['questionIds'] || changes['config']) {
      this.rebuildActiveQuestionStatusSets();
    }
  }

  setMode(mode: PracticeModeValue): void {
    if (this.currentMode === mode) {
      return;
    }
    this.currentMode = mode;
    this.showAnalysis = this.shouldShowAnalysis(this.selectedQuestionId);
    this.rebuildActiveQuestionStatusSets();
    this.modeChange.emit(mode);
    this.cdr.markForCheck();
  }

  private shouldShowAnalysis(questionId?: string): boolean {
    if (this.currentMode === PracticeMode.Memorize) {
      return true;
    }
    return Boolean(questionId && this.answerMap.get(questionId)?.submitted);
  }

  private initializeTrainingRecords(): void {
    this.correctQuestionIds.clear();
    this.incorrectQuestionIds.clear();
    this.trainingRecordIds.clear();

    this.trainingRecords.forEach(training => {
      this.trainingRecordIds.set(training.questionId, training.id);

      if (training.right) {
        this.correctQuestionIds.add(training.questionId);
      } else {
        this.incorrectQuestionIds.add(training.questionId);
      }
    });

    this.initializeQuestions();
  }

  private initializeQuestions(): void {
    // 如果有题目且还没选中，自动选择当前题目集内的最后答题或第一题
    if (this.questionIds.length > 0 && !this.selectedQuestionId) {
      this.selectInitialQuestion(this.getLastTrainedQuestionId());
    }
  }

  private getLastTrainedQuestionId(): string | null {
    if (this.trainingRecords.length === 0 || this.questionIds.length === 0) {
      return null;
    }

    const activeQuestionIdSet = new Set(this.questionIds);
    let bestQuestionId: string | null = null;
    let bestTimestampMs: number | null = null;

    for (const training of this.trainingRecords) {
      if (!training.questionId || !activeQuestionIdSet.has(training.questionId)) {
        continue;
      }

      const currentMs = parseTimestampMs(training.updatedAt);
      const shouldReplace =
        bestQuestionId === null ||
        (currentMs !== null && (bestTimestampMs === null || currentMs >= bestTimestampMs)) ||
        (currentMs === null && bestTimestampMs === null);

      if (shouldReplace) {
        bestQuestionId = training.questionId;
        bestTimestampMs = currentMs;
      }
    }

    return bestQuestionId;
  }

  private selectInitialQuestion(lastTrainedQuestionId: string | null): void {
    // mode为1(背题模式)时，从第一题开始；否则跳转到最新答题
    if (this.currentMode === PracticeMode.Memorize) {
      if (this.questionIds.length > 0) {
        this.onQuestionNumberSelected(this.questionIds[0]);
      }
    } else {
      if (lastTrainedQuestionId && this.questionIds.includes(lastTrainedQuestionId)) {
        this.onQuestionNumberSelected(lastTrainedQuestionId);
      } else if (this.questionIds.length > 0) {
        this.onQuestionNumberSelected(this.questionIds[0]);
      }
    }
  }

  goBack(): void {
    this.backClick.emit();
  }

  async onQuestionNumberSelected(questionId: string): Promise<void> {
    this.selectedQuestionId = questionId;
    this.showAnalysis = this.shouldShowAnalysis(questionId);

    try {
      this.selectedQuestion = await this.practiceData.getQuestionDetail(questionId);
    } catch (err) {
      this.toaster.warn(err instanceof Error ? err.message : '加载题目失败');
    }

    await this.checkFavoriteState(questionId);

    this.showAnalysis = this.shouldShowAnalysis(questionId);
    this.cdr.markForCheck();
  }

  onAnswerChanged(answerId: string): void {
    const savedState = this.answerMap.get(this.selectedQuestionId);
    const currentAnswers = savedState?.answers || new Set<string>();

    if (currentAnswers.has(answerId)) {
      currentAnswers.delete(answerId);
    } else {
      currentAnswers.add(answerId);
    }

    this.answerMap.set(this.selectedQuestionId, {
      answers: currentAnswers,
      submitted: false,
    });
  }

  onSubmitted(submission: AnswerSubmission): void {
    this.showAnalysis = true;
    this.answerMap.set(this.selectedQuestionId, {
      answers: submission.answers,
      submitted: true,
      right: submission.isCorrect,
    });

    // 更新题号状态 Set
    if (submission.isCorrect) {
      this.correctQuestionIds.add(this.selectedQuestionId);
      this.incorrectQuestionIds.delete(this.selectedQuestionId);
    } else {
      this.incorrectQuestionIds.add(this.selectedQuestionId);
      this.correctQuestionIds.delete(this.selectedQuestionId);
    }
    this.rebuildActiveQuestionStatusSets();
    this.cdr.markForCheck();

    const trainingRecordId = this.trainingRecordIds.get(this.selectedQuestionId);

    void this.practiceData
      .saveTrainingAnswer({
        questionId: this.selectedQuestionId,
        questionBankId: this.selectedQuestion?.questionBankId ?? '',
        trainingSource: this.config.trainingSource,
        right: submission.isCorrect,
        existingTrainingId: trainingRecordId,
        questionMeta: {
          content: this.selectedQuestion?.content,
          questionType: this.selectedQuestion?.questionType,
        },
      })
      .then(result => {
        if (result?.id) {
          this.trainingRecordIds.set(this.selectedQuestionId, result.id);
        }
      });
  }

  selectedMultipleChoiceAnswerIds(): Set<string> {
    const savedState = this.answerMap.get(this.selectedQuestionId);
    return savedState?.answers || this.emptyAnswerSet;
  }

  selectedFillBlankAnswers(): string[] {
    const savedState = this.answerMap.get(this.selectedQuestionId);
    return savedState?.answers ? Array.from(savedState.answers) : [];
  }

  onFillBlankAnswerChanged(answers: string[]): void {
    // 暂存填空题答案，但不提交
    this.answerMap.set(this.selectedQuestionId, {
      answers: new Set(answers),
      submitted: false,
    });
  }

  isOptionDisabled(): boolean {
    return this.showAnalysis;
  }

  prev(): void {
    const currentIndex = this.questionIds.findIndex(id => id === this.selectedQuestionId);
    if (currentIndex > 0) {
      this.onQuestionNumberSelected(this.questionIds[currentIndex - 1]);
    }
  }

  next(): void {
    const currentIndex = this.questionIds.findIndex(id => id === this.selectedQuestionId);
    if (currentIndex < this.questionIds.length - 1) {
      this.onQuestionNumberSelected(this.questionIds[currentIndex + 1]);
    }
  }

  isPrevDisabled(): boolean {
    return (
      this.questionIds.length === 0 ||
      this.questionIds.findIndex(id => id === this.selectedQuestionId) === 0
    );
  }

  isNextDisabled(): boolean {
    return (
      this.questionIds.length === 0 ||
      this.questionIds.findIndex(id => id === this.selectedQuestionId) ===
        this.questionIds.length - 1
    );
  }

  async favorite(): Promise<void> {
    const nextState = !this.isFavorited;
    this.isFavorited = nextState;
    this.cdr.markForCheck();
    await this.practiceData.toggleFavorite(this.selectedQuestionId, nextState, {
      content: this.selectedQuestion?.content,
      questionType: this.selectedQuestion?.questionType,
    });
    this.cdr.markForCheck();
  }

  private async checkFavoriteState(questionId: string): Promise<void> {
    this.isFavorited = await this.practiceData.isFavorite(questionId);
    this.cdr.markForCheck();
  }

  private rebuildActiveQuestionStatusSets(): void {
    if (!this.config || this.currentMode === PracticeMode.Memorize) {
      this.activeCorrectQuestionIds = new Set();
      this.activeIncorrectQuestionIds = new Set();
      return;
    }
    const activeIds = new Set(this.questionIds);
    this.activeCorrectQuestionIds = new Set(
      Array.from(this.correctQuestionIds).filter(id => activeIds.has(id)),
    );
    this.activeIncorrectQuestionIds = new Set(
      Array.from(this.incorrectQuestionIds).filter(id => activeIds.has(id)),
    );
  }

  getCorrectQuestionIds(): Set<string> {
    return this.activeCorrectQuestionIds;
  }

  getIncorrectQuestionIds(): Set<string> {
    return this.activeIncorrectQuestionIds;
  }
}
