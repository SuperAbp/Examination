import Dexie, { Table } from 'dexie';
import { QuestionDetailDto } from '@proxy/question-management/questions/models';

export interface OfflineMetaRecord<T = unknown> {
  key: string;
  value: T;
  updatedAt: string;
}

export interface OfflineUserSnapshot {
  tenantId: string | null;
  userId: string;
  userName?: string;
  name?: string;
  savedAt: string;
}

export const ACTIVE_USER_META_KEY = 'activeUser';

export const OFFLINE_PACKAGE_SCHEMA_VERSION = 2;

export const PracticeMode = {
  Practice: 0,
  Memorize: 1,
} as const;

export type PracticeModeValue = (typeof PracticeMode)[keyof typeof PracticeMode];

export const TrainingSource = {
  QuestionBank: 1,
  Favorite: 2,
  Mistake: 3,
} as const;

export type TrainingPositionScope =
  | {
      source: typeof TrainingSource.QuestionBank;
      questionBankId: string;
      type?: number;
      knowledgePointId?: string;
    }
  | {
      source: typeof TrainingSource.Favorite;
      questionId?: string;
      type?: number;
      questionContent?: string;
    }
  | {
      source: typeof TrainingSource.Mistake;
      questionId?: string;
      type?: number;
      questionContent?: string;
    };

export function parseOptionalIntParam(raw: unknown): number | undefined {
  return raw !== undefined && raw !== null && raw !== '' ? +raw : undefined;
}

export function buildTrainingPositionKey(scope: TrainingPositionScope): string | undefined {
  if (scope.source === TrainingSource.QuestionBank) {
    if (!scope.questionBankId) {
      return undefined;
    }
    if (scope.knowledgePointId) {
      return `bank:${scope.questionBankId}:kp:${scope.knowledgePointId}`;
    }
    if (scope.type !== undefined) {
      return `bank:${scope.questionBankId}:type:${scope.type}`;
    }
    return `bank:${scope.questionBankId}:all`;
  }

  return undefined;
}

export function needsPackageSchemaUpgrade(record?: OfflineQuestionBankRecord): boolean {
  return Boolean(record?.downloaded) && (record!.packageSchemaVersion ?? 1) < OFFLINE_PACKAGE_SCHEMA_VERSION;
}

export function parseTimestampMs(value?: string | null): number | null {
  if (!value) {
    return null;
  }
  const ms = Date.parse(value);
  return Number.isFinite(ms) ? ms : null;
}

export interface OfflineQuestionBankRecord {
  id: string;
  title: string;
  remark?: string;
  contentVersion: number;
  packageSchemaVersion?: number;
  questionTypes: number[];
  questionCount: number;
  downloaded: boolean;
  downloadedAt?: string;
}

export interface OfflineKnowledgePointRecord {
  id: string;
  questionBankId: string;
  parentId?: string;
  name: string;
  order: number;
}

export interface OfflineTrainingRecord {
  /** Composite key: `${trainingSource}:${questionId}` */
  key: string;
  id?: string;
  questionId: string;
  questionBankId: string;
  trainingSource: number;
  right: boolean;
  updatedAt: string;
}

export interface OfflineFavoriteRecord {
  questionId: string;
  id?: string;
  questionBankId?: string;
  questionBankTitle?: string;
  questionContent?: string;
  questionType?: number;
  knowledgePointIds?: string[];
  knowledgePoints?: string[];
  creationTime: string;
}

export interface OfflineMistakeRecord {
  questionId: string;
  id?: string;
  questionBankId?: string;
  questionBankTitle?: string;
  questionContent?: string;
  questionType?: number;
  knowledgePointIds?: string[];
  knowledgePoints?: string[];
  errorCount: number;
  lastWrongTime: string;
}

export type SyncQueueItem =
  | {
      /** `training:${trainingSource}:${questionId}` */
      key: string;
      type: 'training';
      questionId: string;
      questionBankId: string;
      trainingSource: number;
      right: boolean;
      clientUpdatedAt: string;
      wrongCountDelta: number;
    }
  | {
      /** `favorite:${questionId}` */
      key: string;
      type: 'favorite';
      questionId: string;
      isFavorite: boolean;
      clientUpdatedAt: string;
    };

export function trainingRecordKey(trainingSource: number, questionId: string): string {
  return `${trainingSource}:${questionId}`;
}

export function trainingSyncKey(trainingSource: number, questionId: string): string {
  return `training:${trainingSource}:${questionId}`;
}

export function favoriteSyncKey(questionId: string): string {
  return `favorite:${questionId}`;
}

export class ExamOfflineDb extends Dexie {
  meta!: Table<OfflineMetaRecord, string>;
  questionBanks!: Table<OfflineQuestionBankRecord, string>;
  knowledgePoints!: Table<OfflineKnowledgePointRecord, string>;
  questions!: Table<QuestionDetailDto, string>;
  trainings!: Table<OfflineTrainingRecord, string>;
  favorites!: Table<OfflineFavoriteRecord, string>;
  mistakes!: Table<OfflineMistakeRecord, string>;
  syncQueue!: Table<SyncQueueItem, string>;

  constructor() {
    super('SuperAbpExamOfflineDb');
    this.version(1).stores({
      meta: '&key',
      questionBanks: '&id, title, contentVersion, downloaded, downloadedAt',
      questions: '&id, questionBankId, questionType, [questionBankId+questionType]',
      trainings: '&key, id, questionId, questionBankId, trainingSource, [questionBankId+trainingSource]',
      favorites: '&questionId, creationTime',
      mistakes: '&questionId, errorCount, lastWrongTime',
      syncQueue: '&key, type, questionId, clientUpdatedAt',
    });
    this.version(2).stores({
      meta: '&key',
      questionBanks: '&id, title, contentVersion, downloaded, downloadedAt',
      knowledgePoints: '&id, questionBankId, parentId',
      questions: '&id, questionBankId, questionType, [questionBankId+questionType]',
      trainings: '&key, id, questionId, questionBankId, trainingSource, [questionBankId+trainingSource]',
      favorites: '&questionId, creationTime',
      mistakes: '&questionId, errorCount, lastWrongTime',
      syncQueue: '&key, type, questionId, clientUpdatedAt',
    });
  }
}

export const offlineDb = new ExamOfflineDb();
