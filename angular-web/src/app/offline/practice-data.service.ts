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
  PracticeQuestionBankSummaryDto,
  QuestionBankDetailDto,
  QuestionBankKnowledgePointNodeDto,
  QuestionBankListDto,
} from '@proxy/question-management/question-banks/models';
import { GetQuestionsInput, QuestionDetailDto } from '@proxy/question-management/questions/models';
import { GetTrainsInput, TrainingListDto } from '@proxy/training-management/models';
import { firstValueFrom, Subject } from 'rxjs';
import {
  buildKnowledgePointTree,
  buildPrunedKnowledgePointTree,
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
    if (!local || !local.downloaded) {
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

  async getQuestionBankTitle(id: string): Promise<string> {
    if (!this.connectivity.isOffline) {
      try {
        const detail = await firstValueFrom(this.questionBankService.get(id));
        return detail.title ?? '';
      } catch {
        // Fallback to local cache
      }
    }

    const local = await offlineDb.questionBanks.get(id);
    return local?.title ?? '';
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
        const bankTitle = pkg.questionBank?.title ?? existing?.title ?? '';
        for (const favQId of favoriteIds) {
          const q = questionMap.get(favQId);
          const existingFav = await offlineDb.favorites.get(favQId);
          await offlineDb.favorites.put({
            questionId: favQId,
            id: existingFav?.id,
            questionBankId: q?.questionBankId ?? existingFav?.questionBankId ?? id,
            questionBankTitle: bankTitle || existingFav?.questionBankTitle,
            questionContent: q?.content ?? existingFav?.questionContent,
            questionType: q?.questionType ?? existingFav?.questionType,
            knowledgePointIds: q?.knowledgePointIds ?? existingFav?.knowledgePointIds,
            knowledgePoints: q?.knowledgePoints ?? existingFav?.knowledgePoints,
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
        const bankQuestionIds = bankQuestions as string[];
        const deletable = bankQuestionIds.filter(qId => !keepSet.has(qId));
        if (deletable.length > 0) {
          await offlineDb.questions.bulkDelete(deletable);
        }
        const hasRetainedQuestions = bankQuestionIds.some(qId => keepSet.has(qId));
        if (hasRetainedQuestions) {
          const existingBank = await offlineDb.questionBanks.get(id);
          if (existingBank) {
            await offlineDb.questionBanks.put({
              ...existingBank,
              questionTypes: [],
              questionCount: 0,
              downloaded: false,
              downloadedAt: undefined,
            });
          }
        } else {
          await offlineDb.knowledgePoints.where('questionBankId').equals(id).delete();
          await offlineDb.questionBanks.delete(id);
        }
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
      [
        offlineDb.questionBanks,
        offlineDb.knowledgePoints,
        offlineDb.favorites,
        offlineDb.mistakes,
        offlineDb.questions,
        offlineDb.trainings,
      ],
      async () => {
        if (pkg.questionBanks?.length) {
          for (const bank of pkg.questionBanks) {
            const existing = await offlineDb.questionBanks.get(bank.id);
            if (existing) {
              await offlineDb.questionBanks.put({
                ...existing,
                title: bank.title,
                remark: bank.remark ?? existing.remark,
              });
            } else {
              await offlineDb.questionBanks.put({
                id: bank.id,
                title: bank.title,
                remark: bank.remark,
                contentVersion: bank.contentVersion,
                questionTypes: [],
                questionCount: 0,
                downloaded: false,
              });
            }
          }
        }

        const kpBankIds = new Set<string>([
          ...(pkg.questionBanks ?? []).map(b => b.id),
          ...(pkg.knowledgePoints ?? []).map(kp => kp.questionBankId),
        ]);
        for (const bankId of kpBankIds) {
          await offlineDb.knowledgePoints.where('questionBankId').equals(bankId).delete();
        }
        if (pkg.knowledgePoints?.length) {
          await offlineDb.knowledgePoints.bulkPut(
            pkg.knowledgePoints.map(kp => ({
              id: kp.id,
              questionBankId: kp.questionBankId,
              parentId: kp.parentId,
              name: kp.name,
              order: kp.order,
            })),
          );
        }

        await offlineDb.favorites.clear();
        if (pkg.favorites?.length) {
          await offlineDb.favorites.bulkPut(
            pkg.favorites
              .filter(f => Boolean(f.questionId))
              .map(f => ({
                questionId: f.questionId!,
                id: f.id,
                questionBankId: f.questionBankId,
                questionBankTitle: f.questionBankTitle,
                questionContent: f.questionContent,
                questionType: f.questionType,
                knowledgePointIds: f.knowledgePointIds,
                knowledgePoints: f.knowledgePoints,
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
                questionBankId: m.questionBankId,
                questionBankTitle: m.questionBankTitle,
                questionContent: m.questionContent,
                questionType: m.questionType,
                knowledgePointIds: m.knowledgePointIds,
                knowledgePoints: m.knowledgePoints,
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

    if (input.isFavorite || input.isMistake) {
      const records = input.isFavorite
        ? await offlineDb.favorites.toArray()
        : await offlineDb.mistakes.toArray();
      const ids = records.map(r => r.questionId);
      const cachedQuestions = await offlineDb.questions.bulkGet(ids);
      let pairs = records
        .map((r, idx) => ({ record: r, question: cachedQuestions[idx] }))
        .filter((p): p is { record: typeof records[number]; question: QuestionDetailDto } =>
          Boolean(p.question),
        );

      if (input.questionId) {
        pairs = pairs.filter(p => p.record.questionId === input.questionId);
      }
      if (input.questionBankId) {
        pairs = pairs.filter(
          p => (p.question.questionBankId ?? p.record.questionBankId) === input.questionBankId,
        );
      }
      if (input.questionType !== undefined && input.questionType !== null) {
        pairs = pairs.filter(p => p.question.questionType === input.questionType);
      }
      if (input.content?.trim()) {
        const kw = input.content.trim().toLowerCase();
        pairs = pairs.filter(p =>
          (p.question.content ?? p.record.questionContent ?? '').toLowerCase().includes(kw),
        );
      }
      if (input.knowledgePointId) {
        const kpRecords = input.questionBankId
          ? await offlineDb.knowledgePoints
              .where('questionBankId')
              .equals(input.questionBankId)
              .toArray()
          : await offlineDb.knowledgePoints.toArray();
        const subtreeIds = collectKnowledgePointSubtreeIds(kpRecords, input.knowledgePointId);
        if (subtreeIds.size === 0) {
          return [];
        }
        pairs = pairs.filter(p =>
          (p.question.knowledgePointIds ?? p.record.knowledgePointIds ?? []).some(kpId =>
            subtreeIds.has(kpId),
          ),
        );
      }
      return pairs.map(p => p.record.questionId);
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
      const [existingMistake, cachedQuestion, cachedBank] = await Promise.all([
        offlineDb.mistakes.get(params.questionId),
        offlineDb.questions.get(params.questionId),
        params.questionBankId ? offlineDb.questionBanks.get(params.questionBankId) : Promise.resolve(undefined),
      ]);
      await offlineDb.mistakes.put({
        questionId: params.questionId,
        id: existingMistake?.id,
        questionBankId: params.questionBankId || existingMistake?.questionBankId || cachedQuestion?.questionBankId,
        questionBankTitle: existingMistake?.questionBankTitle ?? cachedBank?.title,
        questionContent: params.questionMeta?.content ?? existingMistake?.questionContent ?? cachedQuestion?.content ?? '',
        questionType: params.questionMeta?.questionType ?? existingMistake?.questionType ?? cachedQuestion?.questionType ?? 0,
        knowledgePointIds: existingMistake?.knowledgePointIds ?? cachedQuestion?.knowledgePointIds,
        knowledgePoints: existingMistake?.knowledgePoints ?? cachedQuestion?.knowledgePoints,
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
      const [existing, cachedQuestion] = await Promise.all([
        offlineDb.favorites.get(questionId),
        offlineDb.questions.get(questionId),
      ]);
      const bankId = existing?.questionBankId ?? cachedQuestion?.questionBankId;
      const cachedBank = bankId ? await offlineDb.questionBanks.get(bankId) : undefined;
      await offlineDb.favorites.put({
        questionId,
        id: existing?.id,
        questionBankId: bankId,
        questionBankTitle: existing?.questionBankTitle ?? cachedBank?.title,
        questionContent: questionMeta?.content ?? existing?.questionContent ?? cachedQuestion?.content ?? '',
        questionType: questionMeta?.questionType ?? existing?.questionType ?? cachedQuestion?.questionType ?? 0,
        knowledgePointIds: existing?.knowledgePointIds ?? cachedQuestion?.knowledgePointIds,
        knowledgePoints: existing?.knowledgePoints ?? cachedQuestion?.knowledgePoints,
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

  async getFavoriteCount(questionBankId?: string): Promise<number> {
    if (!this.connectivity.isOffline) {
      try {
        return await firstValueFrom(this.favoriteService.getCount(questionBankId));
      } catch {
        // Fallback to local cache
      }
    }

    const favs = await offlineDb.favorites.toArray();
    if (!questionBankId) {
      return favs.length;
    }
    const questions = await offlineDb.questions.bulkGet(favs.map(f => f.questionId));
    return favs.filter((f, idx) => (f.questionBankId ?? questions[idx]?.questionBankId) === questionBankId).length;
  }

  async getMistakeCount(questionBankId?: string): Promise<number> {
    if (!this.connectivity.isOffline) {
      try {
        return await firstValueFrom(this.mistakeService.getCount(questionBankId));
      } catch {
        // Fallback to local cache
      }
    }

    const mistakes = await offlineDb.mistakes.toArray();
    if (!questionBankId) {
      return mistakes.length;
    }
    const questions = await offlineDb.questions.bulkGet(mistakes.map(m => m.questionId));
    return mistakes.filter((m, idx) => (m.questionBankId ?? questions[idx]?.questionBankId) === questionBankId).length;
  }

  async getFavoriteQuestionBanks(): Promise<PracticeQuestionBankSummaryDto[]> {
    if (!this.connectivity.isOffline) {
      try {
        const res = await firstValueFrom(this.favoriteService.getQuestionBanks());
        return res.items ?? [];
      } catch {
        // Fallback to local cache
      }
    }

    const favs = await offlineDb.favorites.toArray();
    return this.buildOfflineBankSummaries(favs);
  }

  async getMistakeQuestionBanks(): Promise<PracticeQuestionBankSummaryDto[]> {
    if (!this.connectivity.isOffline) {
      try {
        const res = await firstValueFrom(this.mistakeService.getQuestionBanks());
        return res.items ?? [];
      } catch {
        // Fallback to local cache
      }
    }

    const mistakes = await offlineDb.mistakes.toArray();
    return this.buildOfflineBankSummaries(mistakes);
  }

  async getFavoriteKnowledgePoints(
    questionBankId: string,
  ): Promise<QuestionBankKnowledgePointNodeDto[]> {
    if (!this.connectivity.isOffline) {
      try {
        const res = await firstValueFrom(this.favoriteService.getKnowledgePoints(questionBankId));
        return res.items ?? [];
      } catch {
        // Fallback to local cache
      }
    }

    const favs = await offlineDb.favorites.toArray();
    return this.buildOfflinePrunedKpTree(questionBankId, favs);
  }

  async getMistakeKnowledgePoints(
    questionBankId: string,
  ): Promise<QuestionBankKnowledgePointNodeDto[]> {
    if (!this.connectivity.isOffline) {
      try {
        const res = await firstValueFrom(this.mistakeService.getKnowledgePoints(questionBankId));
        return res.items ?? [];
      } catch {
        // Fallback to local cache
      }
    }

    const mistakes = await offlineDb.mistakes.toArray();
    return this.buildOfflinePrunedKpTree(questionBankId, mistakes);
  }

  private async buildOfflineBankSummaries(
    records: Array<{ questionId: string; questionBankId?: string; questionBankTitle?: string }>,
  ): Promise<PracticeQuestionBankSummaryDto[]> {
    if (records.length === 0) {
      return [];
    }
    const [questions, banks] = await Promise.all([
      offlineDb.questions.bulkGet(records.map(r => r.questionId)),
      offlineDb.questionBanks.toArray(),
    ]);
    const bankTitleById = new Map(banks.map(b => [b.id, b.title]));
    const counts = new Map<string, { title: string; count: number }>();

    records.forEach((r, idx) => {
      const bankId = r.questionBankId ?? questions[idx]?.questionBankId;
      if (!bankId) {
        return;
      }
      const existing = counts.get(bankId);
      if (existing) {
        existing.count++;
      } else {
        counts.set(bankId, {
          title: r.questionBankTitle ?? bankTitleById.get(bankId) ?? '',
          count: 1,
        });
      }
    });

    return Array.from(counts.entries()).map(([id, info]) => ({
      id,
      title: info.title,
      questionCount: info.count,
    }));
  }

  private async buildOfflinePrunedKpTree(
    questionBankId: string,
    records: Array<{
      questionId: string;
      questionBankId?: string;
      knowledgePointIds?: string[];
      knowledgePoints?: string[];
    }>,
  ): Promise<QuestionBankKnowledgePointNodeDto[]> {
    const [kpRecords, cachedQuestions] = await Promise.all([
      offlineDb.knowledgePoints.where('questionBankId').equals(questionBankId).toArray(),
      offlineDb.questions.bulkGet(records.map(r => r.questionId)),
    ]);
    if (kpRecords.length === 0) {
      return [];
    }

    const bankQuestions: QuestionDetailDto[] = [];
    records.forEach((r, idx) => {
      const q = cachedQuestions[idx];
      const bankId = q?.questionBankId ?? r.questionBankId;
      if (bankId !== questionBankId) {
        return;
      }
      bankQuestions.push(
        q ?? {
          id: r.questionId,
          questionBankId,
          questionType: 0,
          knowledgePointIds: r.knowledgePointIds ?? [],
          knowledgePoints: r.knowledgePoints ?? [],
          options: [],
        },
      );
    });

    return buildPrunedKnowledgePointTree(kpRecords, bankQuestions);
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

    const [rawItems, banks] = await Promise.all([
      offlineDb.favorites.toArray(),
      offlineDb.questionBanks.toArray(),
    ]);
    const bankTitleById = new Map(banks.map(b => [b.id, b.title]));
    const cachedQuestions = await offlineDb.questions.bulkGet(rawItems.map(f => f.questionId));
    let items = rawItems.map((f, idx) => {
      const q = cachedQuestions[idx];
      const bankId = f.questionBankId ?? q?.questionBankId;
      return {
        record: f,
        questionBankId: bankId,
        questionBankTitle: f.questionBankTitle ?? (bankId ? bankTitleById.get(bankId) : undefined) ?? '',
        knowledgePointIds: f.knowledgePointIds ?? q?.knowledgePointIds ?? [],
        knowledgePoints: f.knowledgePoints ?? q?.knowledgePoints ?? [],
        questionContent: f.questionContent ?? q?.content ?? '',
        questionType: f.questionType ?? q?.questionType ?? 0,
      };
    });

    if (input.questionBankId) {
      items = items.filter(i => i.questionBankId === input.questionBankId);
    }
    if (input.knowledgePointId) {
      const kpRecords = input.questionBankId
        ? await offlineDb.knowledgePoints
            .where('questionBankId')
            .equals(input.questionBankId)
            .toArray()
        : await offlineDb.knowledgePoints.toArray();
      const subtreeIds = collectKnowledgePointSubtreeIds(kpRecords, input.knowledgePointId);
      items =
        subtreeIds.size === 0
          ? []
          : items.filter(i => i.knowledgePointIds.some(kpId => subtreeIds.has(kpId)));
    }
    if (input.questionType !== undefined && input.questionType !== null) {
      items = items.filter(i => i.questionType === input.questionType);
    }
    if (input.questionContent?.trim()) {
      const kw = input.questionContent.trim().toLowerCase();
      items = items.filter(i => i.questionContent.toLowerCase().includes(kw));
    }
    items.sort((a, b) =>
      (b.record.creationTime || '').localeCompare(a.record.creationTime || ''),
    );
    const skip = input.skipCount ?? 0;
    const max = input.maxResultCount ?? 10;
    const page = items.slice(skip, skip + max);
    return {
      totalCount: items.length,
      items: page.map(i => ({
        id: i.record.id,
        questionId: i.record.questionId,
        questionBankId: i.questionBankId,
        questionBankTitle: i.questionBankTitle,
        questionContent: i.questionContent,
        questionType: i.questionType,
        knowledgePointIds: i.knowledgePointIds,
        knowledgePoints: i.knowledgePoints,
        creationTime: i.record.creationTime,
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

    const [rawItems, banks] = await Promise.all([
      offlineDb.mistakes.toArray(),
      offlineDb.questionBanks.toArray(),
    ]);
    const bankTitleById = new Map(banks.map(b => [b.id, b.title]));
    const cachedQuestions = await offlineDb.questions.bulkGet(rawItems.map(m => m.questionId));
    let items = rawItems.map((m, idx) => {
      const q = cachedQuestions[idx];
      const bankId = m.questionBankId ?? q?.questionBankId;
      return {
        record: m,
        questionBankId: bankId,
        questionBankTitle: m.questionBankTitle ?? (bankId ? bankTitleById.get(bankId) : undefined) ?? '',
        knowledgePointIds: m.knowledgePointIds ?? q?.knowledgePointIds ?? [],
        knowledgePoints: m.knowledgePoints ?? q?.knowledgePoints ?? [],
        questionContent: m.questionContent ?? q?.content ?? '',
        questionType: m.questionType ?? q?.questionType ?? 0,
      };
    });

    if (input.questionBankId) {
      items = items.filter(i => i.questionBankId === input.questionBankId);
    }
    if (input.knowledgePointId) {
      const kpRecords = input.questionBankId
        ? await offlineDb.knowledgePoints
            .where('questionBankId')
            .equals(input.questionBankId)
            .toArray()
        : await offlineDb.knowledgePoints.toArray();
      const subtreeIds = collectKnowledgePointSubtreeIds(kpRecords, input.knowledgePointId);
      items =
        subtreeIds.size === 0
          ? []
          : items.filter(i => i.knowledgePointIds.some(kpId => subtreeIds.has(kpId)));
    }
    if (input.questionType !== undefined && input.questionType !== null) {
      items = items.filter(i => i.questionType === input.questionType);
    }
    if (input.questionContent?.trim()) {
      const kw = input.questionContent.trim().toLowerCase();
      items = items.filter(i => i.questionContent.toLowerCase().includes(kw));
    }
    items.sort((a, b) =>
      (b.record.lastWrongTime || '').localeCompare(a.record.lastWrongTime || ''),
    );
    const skip = input.skipCount ?? 0;
    const max = input.maxResultCount ?? 10;
    const page = items.slice(skip, skip + max);
    return {
      totalCount: items.length,
      items: page.map(i => ({
        id: i.record.id,
        questionId: i.record.questionId,
        questionBankId: i.questionBankId,
        questionBankTitle: i.questionBankTitle,
        questionContent: i.questionContent,
        questionType: i.questionType,
        knowledgePointIds: i.knowledgePointIds,
        knowledgePoints: i.knowledgePoints,
        errorCount: i.record.errorCount,
        creationTime: i.record.lastWrongTime,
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
