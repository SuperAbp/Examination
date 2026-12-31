import type { PagedAndSortedResultRequestDto } from '@abp/ng.core';

export interface FavoriteListDto {
  id?: string;
  questionId?: string;
  questionBankId?: string;
  questionBankTitle?: string;
  questionContent: string;
  questionType: number;
  knowledgePointIds?: string[];
  knowledgePoints?: string[];
  creationTime?: string;
}

export interface GetFavoritesInput extends PagedAndSortedResultRequestDto {
  questionType?: number;
  questionContent?: string;
  questionBankId?: string;
  knowledgePointId?: string;
}

export interface FavoriteSyncItemDto {
  questionId: string;
  isFavorite: boolean;
  clientUpdatedAt: string;
}

export interface FavoriteSyncInput {
  items: FavoriteSyncItemDto[];
}

export interface FavoriteSyncResultDto {
  syncedCount: number;
  deletedQuestionIds: string[];
}
