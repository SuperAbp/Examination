import { RestService, Rest } from '@abp/ng.core';
import type { ListResultDto, PagedResultDto } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import type { GetMistakesInput, MistakeListDto } from '../mistakes/models';
import type {
  PracticeQuestionBankSummaryDto,
  QuestionBankKnowledgePointNodeDto,
} from '../question-management/question-banks/models';

@Injectable({
  providedIn: 'root',
})
export class MistakeService {
  private restService = inject(RestService);
  apiName = 'Default';
  

  getList = (input: GetMistakesInput, config?: Partial<Rest.Config>) =>
    this.restService.request<any, PagedResultDto<MistakeListDto>>({
      method: 'GET',
      url: '/api/mistakes',
      params: { questionType: input.questionType, questionContent: input.questionContent, questionBankId: input.questionBankId, knowledgePointId: input.knowledgePointId, sorting: input.sorting, skipCount: input.skipCount, maxResultCount: input.maxResultCount },
    },
    { apiName: this.apiName,...config });

  getCount = (questionBankId?: string, config?: Partial<Rest.Config>) =>
    this.restService.request<any, number>({
      method: 'GET',
      url: '/api/mistakes/count',
      params: { questionBankId },
    },
    { apiName: this.apiName,...config });

  getQuestionBanks = (config?: Partial<Rest.Config>) =>
    this.restService.request<any, ListResultDto<PracticeQuestionBankSummaryDto>>({
      method: 'GET',
      url: '/api/mistakes/question-banks',
    },
    { apiName: this.apiName,...config });

  getKnowledgePoints = (questionBankId: string, config?: Partial<Rest.Config>) =>
    this.restService.request<any, ListResultDto<QuestionBankKnowledgePointNodeDto>>({
      method: 'GET',
      url: '/api/mistakes/knowledge-points',
      params: { questionBankId },
    },
    { apiName: this.apiName,...config });
}