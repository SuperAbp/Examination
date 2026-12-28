import { AuthService } from '@abp/ng.core';
import { ToasterService } from '@abp/ng.theme.shared';
import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { FavoriteService, TrainingService } from '@proxy/controllers';
import { FavoriteSyncItemDto } from '@proxy/favorites/models';
import { TrainingSyncItemDto } from '@proxy/training-management/models';
import { BehaviorSubject, firstValueFrom } from 'rxjs';
import {
  favoriteSyncKey,
  offlineDb,
  SyncQueueItem,
  trainingRecordKey,
  trainingSyncKey,
} from './offline-db';
import { ServerConnectivityService } from './server-connectivity.service';

@Injectable({
  providedIn: 'root',
})
export class OfflineSyncService {
  private readonly trainingService = inject(TrainingService);
  private readonly favoriteService = inject(FavoriteService);
  private readonly authService = inject(AuthService);
  private readonly connectivity = inject(ServerConnectivityService);
  private readonly toaster = inject(ToasterService);

  private readonly pendingCountSubject = new BehaviorSubject<number>(0);
  private readonly syncingSubject = new BehaviorSubject<boolean>(false);
  private readonly needsReauthSubject = new BehaviorSubject<boolean>(false);

  readonly pendingCount$ = this.pendingCountSubject.asObservable();
  readonly syncing$ = this.syncingSubject.asObservable();
  readonly needsReauthForSync$ = this.needsReauthSubject.asObservable();

  private initialized = false;
  private wasOffline = false;

  initialize(): void {
    if (this.initialized) {
      return;
    }
    this.initialized = true;
    this.wasOffline = this.connectivity.isOffline;
    void this.refreshPendingCount();

    this.connectivity.isOffline$.subscribe(isOffline => {
      if (this.wasOffline && !isOffline) {
        void this.syncNow();
      }
      this.wasOffline = isOffline;
    });

    // Also attempt sync on startup if online and queue has pending items
    if (!this.connectivity.isOffline) {
      void this.syncNow();
    }
  }

  async refreshPendingCount(): Promise<number> {
    try {
      const count = await offlineDb.syncQueue.count();
      this.pendingCountSubject.next(count);
      return count;
    } catch {
      return 0;
    }
  }

  async enqueueTraining(item: {
    questionId: string;
    questionBankId: string;
    trainingSource: number;
    right: boolean;
    clientUpdatedAt: string;
    wrongCountDelta: number;
  }): Promise<void> {
    const key = trainingSyncKey(item.trainingSource, item.questionId);
    const existing = await offlineDb.syncQueue.get(key);
    const existingDelta =
      existing && existing.type === 'training' ? existing.wrongCountDelta : 0;

    const merged: SyncQueueItem = {
      key,
      type: 'training',
      questionId: item.questionId,
      questionBankId: item.questionBankId,
      trainingSource: item.trainingSource,
      right: item.right,
      clientUpdatedAt: item.clientUpdatedAt,
      wrongCountDelta: existingDelta + Math.max(0, item.wrongCountDelta),
    };

    await offlineDb.syncQueue.put(merged);
    await this.refreshPendingCount();
  }

  async enqueueFavorite(
    questionId: string,
    isFavorite: boolean,
    clientUpdatedAt: string,
  ): Promise<void> {
    const key = favoriteSyncKey(questionId);
    const item: SyncQueueItem = {
      key,
      type: 'favorite',
      questionId,
      isFavorite,
      clientUpdatedAt,
    };
    await offlineDb.syncQueue.put(item);
    await this.refreshPendingCount();
  }

  async syncNow(showEmptyNotice = false): Promise<void> {
    if (this.syncingSubject.value || this.connectivity.isOffline) {
      return;
    }

    const items = await offlineDb.syncQueue.toArray();
    if (items.length === 0) {
      this.needsReauthSubject.next(false);
      await this.refreshPendingCount();
      if (showEmptyNotice) {
        this.toaster.info('当前没有待同步的离线变更');
      }
      return;
    }

    if (!this.authService.isAuthenticated) {
      this.needsReauthSubject.next(true);
      this.toaster.warn('登录状态已失效，请重新登录后继续同步离线刷题记录');
      return;
    }

    this.syncingSubject.next(true);
    this.needsReauthSubject.next(false);

    try {
      const trainingQueue = items.filter(
        (x): x is Extract<SyncQueueItem, { type: 'training' }> => x.type === 'training',
      );
      const favoriteQueue = items.filter(
        (x): x is Extract<SyncQueueItem, { type: 'favorite' }> => x.type === 'favorite',
      );

      const deletedQuestionIds = new Set<string>();
      let syncedTotal = 0;

      if (trainingQueue.length > 0) {
        const payload: TrainingSyncItemDto[] = trainingQueue.map(x => ({
          questionId: x.questionId,
          questionBankId: x.questionBankId,
          trainingSource: x.trainingSource,
          right: x.right,
          clientUpdatedAt: x.clientUpdatedAt,
          wrongCountDelta: x.wrongCountDelta,
        }));

        const res = await firstValueFrom(this.trainingService.sync({ items: payload }));
        syncedTotal += res.syncedCount;
        for (const id of res.deletedQuestionIds ?? []) {
          deletedQuestionIds.add(id);
        }

        if (res.trainings?.length) {
          await offlineDb.trainings.bulkPut(
            res.trainings
              .filter(t => Boolean(t.questionId))
              .map(t => ({
                key: trainingRecordKey(t.trainingSource ?? 1, t.questionId!),
                id: t.id,
                questionId: t.questionId!,
                questionBankId: t.questionBankId ?? '',
                trainingSource: t.trainingSource ?? 1,
                right: t.right,
                updatedAt: t.updatedAt ?? new Date().toISOString(),
              })),
          );
        }

        for (const queued of trainingQueue) {
          const latest = await offlineDb.syncQueue.get(queued.key);
          if (latest && latest.clientUpdatedAt === queued.clientUpdatedAt) {
            await offlineDb.syncQueue.delete(queued.key);
          }
        }
      }

      if (favoriteQueue.length > 0) {
        const payload: FavoriteSyncItemDto[] = favoriteQueue.map(x => ({
          questionId: x.questionId,
          isFavorite: x.isFavorite,
          clientUpdatedAt: x.clientUpdatedAt,
        }));

        const res = await firstValueFrom(this.favoriteService.sync({ items: payload }));
        syncedTotal += res.syncedCount;
        for (const id of res.deletedQuestionIds ?? []) {
          deletedQuestionIds.add(id);
        }

        for (const queued of favoriteQueue) {
          const latest = await offlineDb.syncQueue.get(queued.key);
          if (latest && latest.clientUpdatedAt === queued.clientUpdatedAt) {
            await offlineDb.syncQueue.delete(queued.key);
          }
        }
      }

      if (deletedQuestionIds.size > 0) {
        const ids = Array.from(deletedQuestionIds);
        await offlineDb.questions.bulkDelete(ids);
        await offlineDb.favorites.bulkDelete(ids);
        await offlineDb.mistakes.bulkDelete(ids);
        await offlineDb.trainings.where('questionId').anyOf(ids).delete();
      }

      await this.refreshPendingCount();
      if (syncedTotal > 0 || deletedQuestionIds.size > 0) {
        this.toaster.success(`离线刷题记录已同步（${syncedTotal} 条）`);
      }
    } catch (err) {
      if (err instanceof HttpErrorResponse && err.status === 401) {
        this.needsReauthSubject.next(true);
        this.toaster.warn('登录状态已过期，请重新登录后自动继续同步');
      } else if (err instanceof HttpErrorResponse && (err.status === 0 || err.status >= 502)) {
        this.connectivity.markUnreachable();
      }
    } finally {
      this.syncingSubject.next(false);
    }
  }
}
