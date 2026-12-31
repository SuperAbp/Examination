import type { AuditedEntityDto, PagedAndSortedResultRequestDto } from '@abp/ng.core';

export interface GetMistakesInput extends PagedAndSortedResultRequestDto {
  questionType?: number;
  questionContent?: string;
  questionBankId?: string;
  knowledgePointId?: string;
}

export interface MistakeListDto extends AuditedEntityDto<string> {
  questionId?: string;
  questionBankId?: string;
  questionBankTitle?: string;
  questionContent: string;
  errorCount: number;
  questionType: number;
  knowledgePointIds?: string[];
  knowledgePoints?: string[];
}
