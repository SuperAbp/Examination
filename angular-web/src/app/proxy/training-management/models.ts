import type { EntityDto } from '@abp/ng.core';

export interface GetTrainsInput {
  questionBankId?: string;
  trainingSource?: number;
}

export interface TrainingCreateDto {
  questionBankId?: string;
  questionId?: string;
  trainingSource: number;
  right: boolean;
}

export interface TrainingListDto extends EntityDto<string> {
  questionBankId?: string;
  questionId?: string;
  trainingSource?: number;
  right: boolean;
  updatedAt?: string;
}

export interface TrainingSyncItemDto {
  questionId: string;
  questionBankId: string;
  trainingSource: number;
  right: boolean;
  clientUpdatedAt: string;
  wrongCountDelta: number;
}

export interface TrainingSyncInput {
  items: TrainingSyncItemDto[];
}

export interface TrainingSyncResultDto {
  syncedCount: number;
  skippedCount: number;
  deletedQuestionIds: string[];
  trainings: TrainingListDto[];
}
