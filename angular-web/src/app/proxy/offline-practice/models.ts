import type { FavoriteListDto } from '../favorites/models';
import type { MistakeListDto } from '../mistakes/models';
import type { QuestionDetailDto } from '../question-management/questions/models';
import type { TrainingListDto } from '../training-management/models';

export interface OfflineQuestionBankSummaryDto {
  id: string;
  title: string;
  remark?: string;
  contentVersion: number;
}

export interface OfflineKnowledgePointDto {
  id: string;
  questionBankId: string;
  parentId?: string;
  name: string;
  order: number;
}

export interface UserOfflinePracticePackageDto {
  favorites: FavoriteListDto[];
  mistakes: MistakeListDto[];
  questions: QuestionDetailDto[];
  trainings: TrainingListDto[];
  questionBanks?: OfflineQuestionBankSummaryDto[];
  knowledgePoints?: OfflineKnowledgePointDto[];
}
