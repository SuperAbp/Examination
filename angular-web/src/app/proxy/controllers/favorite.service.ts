import { RestService, Rest } from '@abp/ng.core';
import type { ListResultDto, PagedResultDto } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import type {
  FavoriteListDto,
  FavoriteSyncInput,
  FavoriteSyncResultDto,
  GetFavoritesInput,
} from '../favorites/models';
import type {
  PracticeQuestionBankSummaryDto,
  QuestionBankKnowledgePointNodeDto,
} from '../question-management/question-banks/models';

@Injectable({
  providedIn: 'root',
})
export class FavoriteService {
  private restService = inject(RestService);
  apiName = 'Default';
  

  create = (questionId: string, config?: Partial<Rest.Config>) =>
    this.restService.request<any, void>({
      method: 'POST',
      url: '/api/favorites',
      params: { questionId },
    },
    { apiName: this.apiName,...config });
  

  delete = (questionId: string, config?: Partial<Rest.Config>) =>
    this.restService.request<any, void>({
      method: 'DELETE',
      url: '/api/favorites',
      params: { questionId },
    },
    { apiName: this.apiName,...config });
  

  getByQuestionId = (questionId: string, config?: Partial<Rest.Config>) =>
    this.restService.request<any, boolean>({
      method: 'GET',
      url: `/api/favorites/question/${questionId}`,
    },
    { apiName: this.apiName,...config });
  

  getCount = (questionBankId?: string, config?: Partial<Rest.Config>) =>
    this.restService.request<any, number>({
      method: 'GET',
      url: '/api/favorites/count',
      params: { questionBankId },
    },
    { apiName: this.apiName,...config });

  getQuestionBanks = (config?: Partial<Rest.Config>) =>
    this.restService.request<any, ListResultDto<PracticeQuestionBankSummaryDto>>({
      method: 'GET',
      url: '/api/favorites/question-banks',
    },
    { apiName: this.apiName,...config });

  getKnowledgePoints = (questionBankId: string, config?: Partial<Rest.Config>) =>
    this.restService.request<any, ListResultDto<QuestionBankKnowledgePointNodeDto>>({
      method: 'GET',
      url: '/api/favorites/knowledge-points',
      params: { questionBankId },
    },
    { apiName: this.apiName,...config });
  

  getList = (input: GetFavoritesInput, config?: Partial<Rest.Config>) =>
    this.restService.request<any, PagedResultDto<FavoriteListDto>>({
      method: 'GET',
      url: '/api/favorites',
      params: { questionType: input.questionType, questionContent: input.questionContent, questionBankId: input.questionBankId, knowledgePointId: input.knowledgePointId, sorting: input.sorting, skipCount: input.skipCount, maxResultCount: input.maxResultCount },
    },
    { apiName: this.apiName,...config });

  sync = (input: FavoriteSyncInput, config?: Partial<Rest.Config>) =>
    this.restService.request<any, FavoriteSyncResultDto>(
      {
        method: 'POST',
        url: '/api/favorites/sync',
        body: input,
      },
      { apiName: this.apiName, ...config },
    );
}