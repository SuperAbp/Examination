import type { FullAuditedEntityDto, PagedAndSortedResultRequestDto } from '@abp/ng.core';
import type { QuestionDetailDto } from '../questions/models';
import type { TrainingListDto } from '../../training-management/models';

export interface GetQuestionBanksInput extends PagedAndSortedResultRequestDto {
  title?: string;
}

export interface QuestionBankDetailDto {
  title?: string;
  remark?: string;
  contentVersion: number;
}

export interface QuestionBankListDto extends FullAuditedEntityDto<string> {
  title?: string;
  contentVersion: number;
}

export interface QuestionBankOfflinePackageDto {
  questionBankId: string;
  contentVersion: number;
  notModified: boolean;
  questionBank?: QuestionBankDetailDto;
  questionTypes: number[];
  questions: QuestionDetailDto[];
  trainings: TrainingListDto[];
  favoriteQuestionIds: string[];
}
