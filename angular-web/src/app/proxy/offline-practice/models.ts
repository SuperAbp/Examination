import type { FavoriteListDto } from '../favorites/models';
import type { MistakeListDto } from '../mistakes/models';
import type { QuestionDetailDto } from '../question-management/questions/models';
import type { TrainingListDto } from '../training-management/models';

export interface UserOfflinePracticePackageDto {
  favorites: FavoriteListDto[];
  mistakes: MistakeListDto[];
  questions: QuestionDetailDto[];
  trainings: TrainingListDto[];
}
