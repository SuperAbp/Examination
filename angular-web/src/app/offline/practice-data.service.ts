import { ConfigStateService, ListResultDto, PagedResultDto } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import {
  FavoriteService,
  MistakeService,
  OfflinePracticeService,
  QuestionBankService,
  QuestionService,
  TrainingService,
} from '@proxy/controllers';
import { FavoriteListDto, GetFavoritesInput } from '@proxy/favorites/models';
import { GetMistakesInput, MistakeListDto } from '@proxy/mistakes/models';
import {
  GetQuestionBanksInput,
  QuestionBankDetailDto,
  QuestionBankKnowledgePointNodeDto,
  QuestionBankListDto,
} from '@proxy/question-management/question-banks/models';
import { GetQuestionsInput, QuestionDetailDto } from '@proxy/question-management/questions/models';
import { GetTrainsInput, TrainingListDto } from '@proxy/training-management/models';
import { firstValueFrom, Subject } from 'rxjs';
import {
  buildKnowledgePointTree,
  collectKnowledgePointSubtreeIds,
  flattenKnowledgePointTree,
} from './knowledge-point-tree.util';
import {
  ACTIVE_USER_META_KEY,
  needsPackageSchemaUpgrade,
  OFFLINE_PACKAGE_SCHEMA_VERSION,
  offlineDb,
  OfflineQuestionBankRecord,
  OfflineTrainingRecord,
  OfflineUserSnapshot,
  parseTimestampMs,
  trainingRecordKey,
  TrainingSource,
} from './offline-db';
import { OfflineSyncService } from './offline-sync.service';
import { ServerConnectivityService } from './server-connectivity.service';

export interface QuestionBankCacheStatus {
  downloaded: boolean;
  cachedVersion?: number;
  downloadedAt?: string;
  questionCount?: number;
  hasUpdate: boolean;
}

@Injectable({
  providedIn: 'root',
})
export class PracticeDataService {
  private readonly questionBankService = inject(QuestionBankService);
  private readonly questionService = inject(QuestionService);
  private readonly trainingService = inject(TrainingService);
  private readonly favoriteService = inject(FavoriteService);
  private readonly mistakeService = inject(MistakeService);
  private readonly offlinePracticeService = inject(OfflinePracticeService);
  private readonly connectivity = inject(ServerConnectivityService);
  private readonly offlineSync = inject(OfflineSyncService);
  private readonly configState = inject(ConfigStateService, { optional: true });
  private readonly bankCacheUpdatedSubject = new Subject<string>();
  readonly bankCacheUpdated$ = this.bankCacheUpdatedSubject.asObservable();

  async getQuestionBankCacheMap(): Promise<Map<string, OfflineQuestionBankRecord>> {
    const records = await offlineDb.questionBanks.toArray();
    return new Map(records.map(r => [r.id, r]));
  }

  async getQuestionBankCacheStatus(
    id: string,
    remoteVersion?: number,
  ): Promise<QuestionBankCacheStatus> {
    const local = await offlineDb.questionBanks.get(id);
    if (!local || !local.downloaded) {
      return { downloaded: false, hasUpdate: false };
    }
    const hasUpdate =
      needsPackageSchemaUpgrade(local) ||
      (remoteVersion !== undefined && remoteVersion > (local.contentVersion ?? 0));
    return {
      downloaded: true,
      cachedVersion: local.contentVersion,
      downloadedAt: local.downloadedAt,
      questionCount: local.questionCount,
      hasUpdate,
    };
  }

  async getQuestionBanks(
    input: GetQuestionBanksInput,
  ): Promise<PagedResultDto<QuestionBankListDto>> {
    if (!this.connectivity.isOffline) {
      try {
        const res = await firstValueFrom(this.questionBankService.getList(input));
        return res;
      } catch {
        // Fallback to local cache when backend is unreachable
      }
    }

    let records = await offlineDb.questionBanks.filter(b => b.downloaded).toArray();
    if (input.title?.trim()) {
      const keyword = input.title.trim().toLowerCase();
      records = records.filter(b => b.title.toLowerCase().includes(keyword));
    }
    const skip = input.skipCount ?? 0;
    const max = input.maxResultCount ?? 10;
    const page = records.slice(skip, skip + max);
    return {
      totalCount: records.length,
      items: page.map(b => ({
        id: b.id,
        title: b.title,
        contentVersion: b.contentVersion,
      })),
    };
  }

  async getQuestionBankDetail(
    id: string,
  ): Promise<{ detail: QuestionBankDetailDto; questionTypes: number[] }> {
    if (!this.connectivity.isOffline) {
      try {
        const [detail, typesRes] = await Promise.all([
          firstValueFrom(this.questionBankService.get(id)),
          firstValueFrom(this.questionBankService.getQuestionTypes(id)),
        ]);

        // Silently update cache in background if bank is already cached and has a newer version or older schema
        const local = await offlineDb.questionBanks.get(id);
        if (local?.downloaded && (detail.contentVersion > local.contentVersion || needsPackageSchemaUpgrade(local))) {
          void this.downloadQuestionBank(id);
        }

        return { detail, questionTypes: typesRes.items ?? [] };
      } catch {
        // Fallback to local cache
      }
    }

    const local = await offlineDb.questionBanks.get(id);
    if (!local) {
      throw new Error('该题库尚未缓存，请联网后下载缓存');
    }
    return {
      detail: {
        title: local.title,
        remark: local.remark,
        contentVersion: local.contentVersion,
      },
      questionTypes: local.questionTypes ?? [],
    };
  }

  async getQuestionBankKnowledgePoints(
    id: string,
  ): Promise<QuestionBankKnowledgePointNodeDto[]> {
    if (!this.connectivity.isOffline) {
      try {
        const res = await firstValueFrom(this.questionBankService.getKnowledgePoints(id));
        return res.items ?? [];
      } catch {
        // Fallback to local cache
      }
    }

    const [kpRecords, questions, trainings] = await Promise.all([
      offlineDb.knowledgePoints.where('questionBankId').equals(id).toArray(),
      offlineDb.questions.where('questionBankId').equals(id).toArray(),
      offlineDb.trainings
        .where('[questionBankId+trainingSource]')
        .equals([id, TrainingSource.QuestionBank])
        .toArray(),
    ]);

    const trainedQuestionIds = new Set(trainings.map(t => t.questionId));
    return buildKnowledgePointTree(kpRecords, questions, trainedQuestionIds);
  }

  async downloadQuestionBank(id: string): Promise<{ updated: boolean; questionCount: number }> {
    const existing = await offlineDb.questionBanks.get(id);
    const knownVersion =
      existing?.downloaded && !needsPackageSchemaUpgrade(existing)
        ? existing.contentVersion
        : undefined;
    const pkg = await firstValueFrom(
      this.questionBankService.getOfflinePackage(id, knownVersion),
    );

    if (pkg.notModified && existing) {
      return { updated: false, questionCount: existing.questionCount };
    }

    const now = new Date().toISOString();
    const questions = pkg.questions ?? [];
    const knowledgePoints = flattenKnowledgePointTree(id, pkg.knowledgePoints ?? []);
    const trainings = pkg.trainings ?? [];
    const favoriteIds = pkg.favoriteQuestionIds ?? [];

    await offlineDb.transaction(
      'rw',
      [
        offlineDb.questionBanks,
        offlineDb.knowledgePoints,
        offlineDb.questions,
        offlineDb.trainings,
        offlineDb.favorites,
      ],
      async () => {
        // Remove stale questions for this bank that are not in favorites/mistakes
        const oldQuestions = await offlineDb.questions.where('questionBankId').equals(id).toArray();
        const newIds = new Set(questions.map(q => q.id!).filter(Boolean));
        const staleIds = oldQuestions.map(q => q.id!).filter(qId => qId && !newIds.has(qId));
        if (staleIds.length > 0) {
          await offlineDb.questions.bulkDelete(staleIds);
        }

        if (questions.length > 0) {
          await offlineDb.questions.bulkPut(questions);
        }

        await offlineDb.knowledgePoints.where('questionBankId').equals(id).delete();
        if (knowledgePoints.length > 0) {
          await offlineDb.knowledgePoints.bulkPut(knowledgePoints);
        }

        await offlineDb.questionBanks.put({
          id,
          title: pkg.questionBank?.title ?? existing?.title ?? '',
          remark: pkg.questionBank?.remark ?? existing?.remark,
          contentVersion: pkg.contentVersion,
          packageSchemaVersion: OFFLINE_PACKAGE_SCHEMA_VERSION,
          questionTypes: pkg.questionTypes ?? [],
          questionCount: questions.length,
          downloaded: true,
          downloadedAt: now,
        });

        if (trainings.length > 0) {
          await offlineDb.trainings.bulkPut(
            trainings
              .filter(t => Boolean(t.questionId))
              .map(t => ({
                key: trainingRecordKey(t.trainingSource ?? 1, t.questionId!),
                id: t.id,
                questionId: t.questionId!,
                questionBankId: t.questionBankId ?? id,
                trainingSource: t.trainingSource ?? 1,
                right: t.right,
                updatedAt: t.updatedAt ?? now,
              })),
          );
        }

        const questionMap = new Map(questions.map(q => [q.id!, q]));
        for (const favQId of favoriteIds) {
          const q = questionMap.get(favQId);
          const existingFav = await offlineDb.favorites.get(favQId);
          await offlineDb.favorites.put({
            questionId: favQId,
            id: existingFav?.id,
            questionContent: q?.content ?? existingFav?.questionContent,
            questionType: q?.questionType ?? existingFav?.questionType,
            creationTime: existingFav?.creationTime ?? now,
          });
        }
      },
    );

    this.bankCacheUpdatedSubject.next(id);
    return { updated: true, questionCount: questions.length };
  }

  async downloadAllQuestionBanks(
    onProgress?: (completed: number, total: number) => void,
  ): Promise<{ total: number; updated: number }> {
    const list = await firstValueFrom(
      this.questionBankService.getList({ skipCount: 0, maxResultCount: 1000 }),
    );
    const items = list.items ?? [];
    let updated = 0;
    for (let i = 0; i < items.length; i++) {
      const item = items[i];
      if (item.id) {
        const res = await this.downloadQuestionBank(item.id);
        if (res.updated) {
          updated++;
        }
      }
      onProgress?.(i + 1, items.length);
    }
    return { total: items.length, updated };
  }

  async clearQuestionBankCache(id: string): Promise<void> {
    await offlineDb.transaction(
      'rw',
      [
        offlineDb.questionBanks,
        offlineDb.knowledgePoints,
        offlineDb.questions,
        offlineDb.favorites,
        offlineDb.mistakes,
      ],
      async () => {
        const [favIds, mistakeIds, bankQuestions] = await Promise.all([
          offlineDb.favorites.toCollection().primaryKeys(),
          offlineDb.mistakes.toCollection().primaryKeys(),
          offlineDb.questions.where('questionBankId').equals(id).primaryKeys(),
        ]);
        const keepSet = new Set<string>([...(favIds as string[]), ...(mistakeIds as string[])]);
        const deletable = (bankQuestions as string[]).filter(qId => !keepSet.has(qId));
        if (deletable.length > 0) {
          await offlineDb.questions.bulkDelete(deletable);
        }
        await offlineDb.knowledgePoints.where('questionBankId').equals(id).delete();
        await offlineDb.questionBanks.delete(id);
      },
    );
    this.bankCacheUpdatedSubject.next(id);
  }

  async syncUserPracticePackage(): Promise<{
    favoritesCount: number;
    mistakesCount: number;
    questionsCount: number;
  }> {
    const pkg = await firstValueFrom(this.offlinePracticeService.getUserPracticePackage());
    const now = new Date().toISOString();

    await offlineDb.transaction(
      'rw',
      [offlineDb.favorites, offlineDb.mistakes, offlineDb.questions, offlineDb.trainings],
      async () => {
        await offlineDb.favorites.clear();
        if (pkg.favorites?.length) {
          await offlineDb.favorites.bulkPut(
            pkg.favorites
              .filter(f => Boolean(f.questionId))
              .map(f => ({
                questionId: f.questionId!,
                id: f.id,
                questionContent: f.questionContent,
                questionType: f.questionType,
                creationTime: f.creationTime ?? now,
              })),
          );
        }

        await offlineDb.mistakes.clear();
        if (pkg.mistakes?.length) {
          await offlineDb.mistakes.bulkPut(
            pkg.mistakes
              .filter(m => Boolean(m.questionId))
              .map(m => ({
                questionId: m.questionId!,
                id: m.id,
                questionContent: m.questionContent,
                questionType: m.questionType,
                errorCount: m.errorCount,
                lastWrongTime:
                  m.lastModificationTime instanceof Date
                    ? m.lastModificationTime.toISOString()
                    : m.creationTime instanceof Date
                      ? m.creationTime.toISOString()
                      : String(m.lastModificationTime ?? m.creationTime ?? now),
              })),
          );
        }

        if (pkg.questions?.length) {
          await offlineDb.questions.bulkPut(pkg.questions);
        }

        if (pkg.trainings?.length) {
          await offlineDb.trainings.bulkPut(
            pkg.trainings
              .filter(t => Boolean(t.questionId))
              .map(t => ({
                key: trainingRecordKey(t.trainingSource ?? 1, t.questionId!),
                id: t.id,
                questionId: t.questionId!,
                questionBankId: t.questionBankId ?? '',
                trainingSource: t.trainingSource ?? 1,
                right: t.right,
                updatedAt: t.updatedAt ?? now,
              })),
          );
        }
      },
    );

    return {
      favoritesCount: pkg.favorites?.length ?? 0,
      mistakesCount: pkg.mistakes?.length ?? 0,
      questionsCount: pkg.questions?.length ?? 0,
    };
  }

  async getQuestionIds(input: GetQuestionsInput): Promise<string[]> {
    if (!this.connectivity.isOffline) {
      try {
        const res = await firstValueFrom(this.questionService.getList(input));
        return (res.items ?? []).map(q => q.id!).filter(Boolean);
      } catch {
        // Fallback to local cache
      }
    }

    if (input.isFavorite) {
      let favs = await offlineDb.favorites.toArray();
      if (input.questionType !== undefined && input.questionType !== null) {
        favs = favs.filter(f => f.questionType === input.questionType);
      }
      if (input.content?.trim()) {
        const kw = input.content.trim().toLowerCase();
        favs = favs.filter(f => (f.questionContent ?? '').toLowerCase().includes(kw));
      }
      const favIds = favs.map(f => f.questionId);
      const cachedQuestions = await offlineDb.questions.bulkGet(favIds);
      return favIds.filter((_, idx) => Boolean(cachedQuestions[idx]));
    }

    if (input.questionBankId) {
      let questions: QuestionDetailDto[];
      if (input.questionType !== undefined && input.questionType !== null) {
        questions = await offlineDb.questions
          .where('[questionBankId+questionType]')
          .equals([input.questionBankId, input.questionType])
          .toArray();
      } else {
        questions = await offlineDb.questions
          .where('questionBankId')
          .equals(input.questionBankId)
          .toArray();
      }

      if (input.knowledgePointId) {
        const kpRecords = await offlineDb.knowledgePoints
          .where('questionBankId')
          .equals(input.questionBankId)
          .toArray();
        const subtreeIds = collectKnowledgePointSubtreeIds(kpRecords, input.knowledgePointId);
        if (subtreeIds.size === 0) {
          return [];
        }
        questions = questions.filter(q =>
          q.knowledgePointIds?.some(kpId => subtreeIds.has(kpId)),
        );
      }

      return questions.map(q => q.id!).filter(Boolean);
    }

    if (input.questionId) {
      const q = await offlineDb.questions.get(input.questionId);
      return q?.id ? [q.id] : [];
    }

    return [];
  }

  async getQuestionDetail(id: string): Promise<QuestionDetailDto> {
    if (!this.connectivity.isOffline) {
      try {
        const detail = await firstValueFrom(this.questionService.get(id));
        if (detail?.id) {
          await offlineDb.questions.put(detail);
        }
        return detail;
      } catch {
        // Fallback to local cache
      }
    }

    const cached = await offlineDb.questions.get(id);
    if (!cached) {
      throw new Error('该题目尚未缓存，请联网后同步离线缓存');
    }
    return cached;
  }

  async getTrainings(input: GetTrainsInput): Promise<ListResultDto<TrainingListDto>> {
    if (!this.connectivity.isOffline) {
      try {
        const res = await firstValueFrom(this.trainingService.getList(input));
        const now = new Date().toISOString();
        if (res.items?.length) {
          await offlineDb.trainings.bulkPut(
            res.items
              .filter(t => Boolean(t.questionId))
              .map(t => ({
                key: trainingRecordKey(t.trainingSource ?? input.trainingSource ?? 1, t.questionId!),
                id: t.id,
                questionId: t.questionId!,
                questionBankId: t.questionBankId ?? input.questionBankId ?? '',
                trainingSource: t.trainingSource ?? input.trainingSource ?? 1,
                right: t.right,
                updatedAt: t.updatedAt ?? now,
              })),
          );
        }
        return res;
      } catch {
        // Fallback to local cache
      }
    }

    let records: OfflineTrainingRecord[];
    if (input.questionBankId && input.trainingSource !== undefined) {
      records = await offlineDb.trainings
        .where('[questionBankId+trainingSource]')
        .equals([input.questionBankId, input.trainingSource])
        .toArray();
    } else if (input.trainingSource !== undefined) {
      records = await offlineDb.trainings
        .where('trainingSource')
        .equals(input.trainingSource)
        .toArray();
    } else {
      records = await offlineDb.trainings.toArray();
    }

    records.sort((a, b) => {
      const timeA = parseTimestampMs(a.updatedAt);
      const timeB = parseTimestampMs(b.updatedAt);
      if (timeA !== null && timeB !== null && timeA !== timeB) {
        return timeA - timeB;
      }
      if (timeA === null && timeB !== null) {
        return -1;
      }
      if (timeA !== null && timeB === null) {
        return 1;
      }
      return a.questionId.localeCompare(b.questionId);
    });

    return {
      items: records.map(r => ({
        id: r.id,
        questionId: r.questionId,
        questionBankId: r.questionBankId,
        trainingSource: r.trainingSource,
        right: r.right,
        updatedAt: r.updatedAt,
      })),
    };
  }

  async saveTrainingAnswer(params: {
    questionId: string;
    questionBankId: string;
    trainingSource: number;
    right: boolean;
    existingTrainingId?: string;
    questionMeta?: { content?: string; questionType?: number };
  }): Promise<TrainingListDto> {
    const now = new Date().toISOString();
    const key = trainingRecordKey(params.trainingSource, params.questionId);
    const existingLocal = await offlineDb.trainings.get(key);
    const trainingId = params.existingTrainingId ?? existingLocal?.id;

    // Update local training cache immediately
    await offlineDb.trainings.put({
      key,
      id: trainingId,
      questionId: params.questionId,
      questionBankId: params.questionBankId,
      trainingSource: params.trainingSource,
      right: params.right,
      updatedAt: now,
    });

    // If answered wrong, immediately update local mistakes table
    if (!params.right) {
      const existingMistake = await offlineDb.mistakes.get(params.questionId);
      await offlineDb.mistakes.put({
        questionId: params.questionId,
        id: existingMistake?.id,
        questionContent: params.questionMeta?.content ?? existingMistake?.questionContent ?? '',
        questionType: params.questionMeta?.questionType ?? existingMistake?.questionType ?? 0,
        errorCount: (existingMistake?.errorCount ?? 0) + 1,
        lastWrongTime: now,
      });
    }

    if (!this.connectivity.isOffline) {
      try {
        if (trainingId) {
          await firstValueFrom(this.trainingService.setIsRight(trainingId, params.right));
          return {
            id: trainingId,
            questionId: params.questionId,
            questionBankId: params.questionBankId,
            trainingSource: params.trainingSource,
            right: params.right,
            updatedAt: now,
          };
        } else {
          const created = await firstValueFrom(
            this.trainingService.create({
              questionBankId: params.questionBankId,
              questionId: params.questionId,
              trainingSource: params.trainingSource,
              right: params.right,
            }),
          );
          await offlineDb.trainings.put({
            key,
            id: created.id,
            questionId: params.questionId,
            questionBankId: params.questionBankId,
            trainingSource: params.trainingSource,
            right: params.right,
            updatedAt: created.updatedAt ?? now,
          });
          return created;
        }
      } catch {
        // Network failed mid-request -> enqueue for offline sync
      }
    }

    await this.offlineSync.enqueueTraining({
      questionId: params.questionId,
      questionBankId: params.questionBankId,
      trainingSource: params.trainingSource,
      right: params.right,
      clientUpdatedAt: now,
      wrongCountDelta: params.right ? 0 : 1,
    });

    return {
      id: trainingId,
      questionId: params.questionId,
      questionBankId: params.questionBankId,
      trainingSource: params.trainingSource,
      right: params.right,
      updatedAt: now,
    };
  }

  async isFavorite(questionId: string): Promise<boolean> {
    if (!this.connectivity.isOffline) {
      try {
        const fav = await firstValueFrom(this.favoriteService.getByQuestionId(questionId));
        if (fav) {
          const existing = await offlineDb.favorites.get(questionId);
          if (!existing) {
            await offlineDb.favorites.put({
              questionId,
              creationTime: new Date().toISOString(),
            });
          }
        }
        return fav;
      } catch {
        // Fallback to local cache
      }
    }

    return Boolean(await offlineDb.favorites.get(questionId));
  }

  async toggleFavorite(
    questionId: string,
    nextIsFavorite: boolean,
    questionMeta?: { content?: string; questionType?: number },
  ): Promise<void> {
    const now = new Date().toISOString();

    if (nextIsFavorite) {
      const existing = await offlineDb.favorites.get(questionId);
      await offlineDb.favorites.put({
        questionId,
        id: existing?.id,
        questionContent: questionMeta?.content ?? existing?.questionContent ?? '',
        questionType: questionMeta?.questionType ?? existing?.questionType ?? 0,
        creationTime: existing?.creationTime ?? now,
      });
    } else {
      await offlineDb.favorites.delete(questionId);
    }

    if (!this.connectivity.isOffline) {
      try {
        if (nextIsFavorite) {
          await firstValueFrom(this.favoriteService.create(questionId));
        } else {
          await firstValueFrom(this.favoriteService.delete(questionId));
        }
        return;
      } catch {
        // Fallback to offline sync queue
      }
    }

    await this.offlineSync.enqueueFavorite(questionId, nextIsFavorite, now);
  }

  async getFavoritesList(input: GetFavoritesInput): Promise<PagedResultDto<FavoriteListDto>> {
    if (!this.connectivity.isOffline) {
      try {
        const res = await firstValueFrom(this.favoriteService.getList(input));
        return res;
      } catch {
        // Fallback to local cache
      }
    }

    let items = await offlineDb.favorites.toArray();
    if (input.questionType !== undefined && input.questionType !== null) {
      items = items.filter(f => f.questionType === input.questionType);
    }
    if (input.questionContent?.trim()) {
      const kw = input.questionContent.trim().toLowerCase();
      items = items.filter(f => (f.questionContent ?? '').toLowerCase().includes(kw));
    }
    items.sort((a, b) => (b.creationTime || '').localeCompare(a.creationTime || ''));
    const skip = input.skipCount ?? 0;
    const max = input.maxResultCount ?? 10;
    const page = items.slice(skip, skip + max);
    return {
      totalCount: items.length,
      items: page.map(f => ({
        id: f.id,
        questionId: f.questionId,
        questionContent: f.questionContent ?? '',
        questionType: f.questionType ?? 0,
        creationTime: f.creationTime,
      })),
    };
  }

  async getMistakesList(input: GetMistakesInput): Promise<PagedResultDto<MistakeListDto>> {
    if (!this.connectivity.isOffline) {
      try {
        const res = await firstValueFrom(this.mistakeService.getList(input));
        return res;
      } catch {
        // Fallback to local cache
      }
    }

    let items = await offlineDb.mistakes.toArray();
    if (input.questionType !== undefined && input.questionType !== null) {
      items = items.filter(m => m.questionType === input.questionType);
    }
    if (input.questionContent?.trim()) {
      const kw = input.questionContent.trim().toLowerCase();
      items = items.filter(m => (m.questionContent ?? '').toLowerCase().includes(kw));
    }
    items.sort((a, b) => (b.lastWrongTime || '').localeCompare(a.lastWrongTime || ''));
    const skip = input.skipCount ?? 0;
    const max = input.maxResultCount ?? 10;
    const page = items.slice(skip, skip + max);
    return {
      totalCount: items.length,
      items: page.map(m => ({
        id: m.id,
        questionId: m.questionId,
        questionContent: m.questionContent ?? '',
        questionType: m.questionType ?? 0,
        errorCount: m.errorCount,
        creationTime: m.lastWrongTime,
      })),
    };
  }

  async getTrainingPosition(positionKey: string): Promise<number | null> {
    if (!positionKey) {
      return null;
    }
    try {
      const metaKey = await this.resolveTrainingPositionMetaKey(positionKey);
      const record = await offlineDb.meta.get(metaKey);
      const value = record?.value;
      return typeof value === 'number' && Number.isInteger(value) && value >= 0 ? value : null;
    } catch {
      return null;
    }
  }

  async saveTrainingPosition(positionKey: string, index: number): Promise<void> {
    if (!positionKey || !Number.isInteger(index) || index < 0) {
      return;
    }
    try {
      const metaKey = await this.resolveTrainingPositionMetaKey(positionKey);
      await offlineDb.meta.put({
        key: metaKey,
        value: index,
        updatedAt: new Date().toISOString(),
      });
    } catch {
      // Ignore storage errors
    }
  }

  private async resolveTrainingPositionMetaKey(positionKey: string): Promise<string> {
    const currentUser = this.configState?.getDeep('currentUser');
    if (currentUser?.isAuthenticated && currentUser.id) {
      const tenantId = this.configState?.getDeep('currentTenant.id') ?? 'host';
      return `trainingPosition:${tenantId}:${currentUser.id}:${positionKey}`;
    }

    const record = await offlineDb.meta.get(ACTIVE_USER_META_KEY);
    const snapshot = record?.value as OfflineUserSnapshot | undefined;
    const tenantId = snapshot?.tenantId ?? 'host';
    const userId = snapshot?.userId ?? 'anonymous';
    return `trainingPosition:${tenantId}:${userId}:${positionKey}`;
  }
}
