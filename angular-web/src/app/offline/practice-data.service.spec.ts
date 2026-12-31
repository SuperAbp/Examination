import { TestBed } from '@angular/core/testing';
import {
  FavoriteService,
  MistakeService,
  OfflinePracticeService,
  QuestionBankService,
  QuestionService,
  TrainingService,
} from '@proxy/controllers';
import { QuestionBankOfflinePackageDto } from '@proxy/question-management/question-banks/models';
import { of, throwError } from 'rxjs';
import { buildTrainingPositionKey, offlineDb, TrainingSource } from './offline-db';
import { OfflineSyncService } from './offline-sync.service';
import { PracticeDataService } from './practice-data.service';
import { ServerConnectivityService } from './server-connectivity.service';

describe('PracticeDataService - knowledge points & offline cache v2', () => {
  let service: PracticeDataService;
  let questionBankServiceSpy: jasmine.SpyObj<QuestionBankService>;
  let questionServiceSpy: jasmine.SpyObj<QuestionService>;
  let trainingServiceSpy: jasmine.SpyObj<TrainingService>;
  let favoriteServiceSpy: jasmine.SpyObj<FavoriteService>;
  let mistakeServiceSpy: jasmine.SpyObj<MistakeService>;
  let offlinePracticeServiceSpy: jasmine.SpyObj<OfflinePracticeService>;
  let offlineSyncSpy: jasmine.SpyObj<OfflineSyncService>;
  let connectivityStub: { isOffline: boolean };

  const bankId = 'bank-1';
  const kpRootId = 'kp-root';
  const kpChildId = 'kp-child';
  const kpEmptyId = 'kp-empty';

  function buildSamplePackage(version = 3): QuestionBankOfflinePackageDto {
    return {
      questionBankId: bankId,
      contentVersion: version,
      notModified: false,
      questionBank: {
        title: '数据结构题库',
        remark: '核心考点',
        contentVersion: version,
      },
      questionTypes: [0, 1],
      knowledgePoints: [
        {
          id: kpRootId,
          name: '线性表',
          questionCount: 2,
          trainedCount: 1,
          children: [
            {
              id: kpChildId,
              parentId: kpRootId,
              name: '链表',
              questionCount: 1,
              trainedCount: 1,
              children: [],
            },
          ],
        },
        {
          id: kpEmptyId,
          name: '空知识点',
          questionCount: 0,
          trainedCount: 0,
          children: [],
        },
      ],
      questions: [
        {
          id: 'q-1',
          questionBankId: bankId,
          questionType: 0,
          content: '单链表逆置',
          knowledgePointIds: [kpRootId, kpChildId],
          knowledgePoints: ['线性表', '链表'],
          options: [],
        },
        {
          id: 'q-2',
          questionBankId: bankId,
          questionType: 1,
          content: '顺序表扩容',
          knowledgePointIds: [kpRootId],
          knowledgePoints: ['线性表'],
          options: [],
        },
        {
          id: 'q-3',
          questionBankId: bankId,
          questionType: 0,
          content: '未绑定知识点的题目',
          knowledgePointIds: [],
          knowledgePoints: [],
          options: [],
        },
      ],
      trainings: [
        {
          id: 't-1',
          questionId: 'q-1',
          questionBankId: bankId,
          trainingSource: 1,
          right: true,
          updatedAt: '2026-01-01T10:00:00.000Z',
        },
      ],
      favoriteQuestionIds: [],
    };
  }

  beforeEach(async () => {
    await Promise.all(offlineDb.tables.map(table => table.clear()));

    questionBankServiceSpy = jasmine.createSpyObj<QuestionBankService>('QuestionBankService', [
      'get',
      'getList',
      'getQuestionTypes',
      'getKnowledgePoints',
      'getOfflinePackage',
    ]);
    questionServiceSpy = jasmine.createSpyObj<QuestionService>('QuestionService', [
      'get',
      'getIds',
      'getList',
    ]);
    trainingServiceSpy = jasmine.createSpyObj<TrainingService>('TrainingService', [
      'getList',
      'create',
      'setIsRight',
    ]);
    favoriteServiceSpy = jasmine.createSpyObj<FavoriteService>('FavoriteService', [
      'getByQuestionId',
      'create',
      'delete',
      'getList',
    ]);
    mistakeServiceSpy = jasmine.createSpyObj<MistakeService>('MistakeService', ['getList']);
    offlinePracticeServiceSpy = jasmine.createSpyObj<OfflinePracticeService>(
      'OfflinePracticeService',
      ['getUserPracticePackage'],
    );
    offlineSyncSpy = jasmine.createSpyObj<OfflineSyncService>('OfflineSyncService', [
      'enqueueTraining',
      'enqueueFavorite',
    ]);
    offlineSyncSpy.enqueueTraining.and.resolveTo();
    offlineSyncSpy.enqueueFavorite.and.resolveTo();
    connectivityStub = { isOffline: false };

    TestBed.configureTestingModule({
      providers: [
        PracticeDataService,
        { provide: QuestionBankService, useValue: questionBankServiceSpy },
        { provide: QuestionService, useValue: questionServiceSpy },
        { provide: TrainingService, useValue: trainingServiceSpy },
        { provide: FavoriteService, useValue: favoriteServiceSpy },
        { provide: MistakeService, useValue: mistakeServiceSpy },
        { provide: OfflinePracticeService, useValue: offlinePracticeServiceSpy },
        { provide: OfflineSyncService, useValue: offlineSyncSpy },
        { provide: ServerConnectivityService, useValue: connectivityStub },
      ],
    });

    service = TestBed.inject(PracticeDataService);
  });

  afterEach(async () => {
    await Promise.all(offlineDb.tables.map(table => table.clear()));
  });

  it('computes deduplicated subtree counts offline and updates trainedCount after an offline answer', async () => {
    questionBankServiceSpy.getOfflinePackage.and.returnValue(of(buildSamplePackage()));
    questionBankServiceSpy.getKnowledgePoints.and.returnValue(
      throwError(() => new Error('offline')),
    );

    await service.downloadQuestionBank(bankId);

    connectivityStub.isOffline = true;
    const beforeAnswer = await service.getQuestionBankKnowledgePoints(bankId);

    expect(beforeAnswer.length).toBe(2);
    expect(beforeAnswer[0].id).toBe(kpRootId);
    expect(beforeAnswer[0].name).toBe('线性表');
    // q-1 belongs to both kpRootId and kpChildId -> must be deduplicated to 2 total, 1 trained
    expect(beforeAnswer[0].questionCount).toBe(2);
    expect(beforeAnswer[0].trainedCount).toBe(1);
    expect(beforeAnswer[0].children.length).toBe(1);
    expect(beforeAnswer[0].children[0].id).toBe(kpChildId);
    expect(beforeAnswer[0].children[0].questionCount).toBe(1);
    expect(beforeAnswer[0].children[0].trainedCount).toBe(1);
    expect(beforeAnswer[1].id).toBe(kpEmptyId);
    expect(beforeAnswer[1].questionCount).toBe(0);
    expect(beforeAnswer[1].trainedCount).toBe(0);

    await service.saveTrainingAnswer({
      questionId: 'q-2',
      questionBankId: bankId,
      trainingSource: 1,
      right: true,
    });

    const afterAnswer = await service.getQuestionBankKnowledgePoints(bankId);
    expect(afterAnswer[0].trainedCount).toBe(2);
    expect(afterAnswer[0].children[0].trainedCount).toBe(1);
  });

  it('filters question ids by knowledge point subtree offline and deduplicates shared questions', async () => {
    questionBankServiceSpy.getOfflinePackage.and.returnValue(of(buildSamplePackage()));
    await service.downloadQuestionBank(bankId);

    connectivityStub.isOffline = true;

    const rootIds = await service.getQuestionIds({
      questionBankId: bankId,
      knowledgePointId: kpRootId,
      isFavorite: false,
    });
    expect(rootIds.sort()).toEqual(['q-1', 'q-2']);

    const childIds = await service.getQuestionIds({
      questionBankId: bankId,
      knowledgePointId: kpChildId,
      isFavorite: false,
    });
    expect(childIds).toEqual(['q-1']);

    const missingIds = await service.getQuestionIds({
      questionBankId: bankId,
      knowledgePointId: 'kp-other-bank',
      isFavorite: false,
    });
    expect(missingIds).toEqual([]);
  });

  it('ignores cached contentVersion and forces full v2 refresh when local cache is v1, and clears knowledge points on cache clear', async () => {
    // Seed a legacy v1 cache entry (no packageSchemaVersion)
    await offlineDb.questionBanks.put({
      id: bankId,
      title: '旧版缓存题库',
      contentVersion: 3,
      questionTypes: [0],
      questionCount: 1,
      downloaded: true,
      downloadedAt: '2026-01-01T00:00:00.000Z',
    });

    questionBankServiceSpy.getOfflinePackage.and.returnValue(of(buildSamplePackage(3)));
    questionBankServiceSpy.get.and.returnValue(
      of({ title: '数据结构题库', contentVersion: 3 }),
    );
    questionBankServiceSpy.getQuestionTypes.and.returnValue(of({ items: [0, 1] }));

    // Opening bank detail online when v1 cache has same contentVersion should trigger background upgrade
    await service.getQuestionBankDetail(bankId);
    // Allow microtasks of background download to settle
    await new Promise(resolve => setTimeout(resolve, 20));

    expect(questionBankServiceSpy.getOfflinePackage).toHaveBeenCalledWith(bankId, undefined);

    // Clearing cache removes knowledge points as well
    await service.clearQuestionBankCache(bankId);
    connectivityStub.isOffline = true;
    const afterClear = await service.getQuestionBankKnowledgePoints(bankId);
    expect(afterClear).toEqual([]);
  });

  it('returns offline trainings ordered by updatedAt ascending even across fractional seconds and timezone offsets', async () => {
    await offlineDb.trainings.bulkPut([
      {
        key: '1:q-1',
        id: 't-1',
        questionId: 'q-1',
        questionBankId: bankId,
        trainingSource: 1,
        right: false,
        // 10:00:00.500 UTC (later than 10:00:00Z, even though '.' < 'Z' lexicographically)
        updatedAt: '2026-07-01T10:00:00.5Z',
      },
      {
        key: '1:q-2',
        id: 't-2',
        questionId: 'q-2',
        questionBankId: bankId,
        trainingSource: 1,
        right: true,
        // 09:59:00 UTC expressed in +08:00 (17:59 > 10:00 lexicographically, but earlier in epoch ms)
        updatedAt: '2026-07-01T17:59:00+08:00',
      },
      {
        key: '1:q-3',
        id: 't-3',
        questionId: 'q-3',
        questionBankId: bankId,
        trainingSource: 1,
        right: true,
        updatedAt: '2026-07-01T10:00:00Z',
      },
    ]);

    connectivityStub.isOffline = true;
    const result = await service.getTrainings({
      questionBankId: bankId,
      trainingSource: 1,
    });

    expect((result.items ?? []).map(t => t.questionId)).toEqual(['q-2', 'q-3', 'q-1']);
  });

  it('persists and isolates training positions by entry scope and (tenantId, userId)', async () => {
    await offlineDb.meta.put({
      key: 'activeUser',
      value: { tenantId: 'tenant-a', userId: 'user-1', savedAt: '2026-07-01T00:00:00Z' },
      updatedAt: '2026-07-01T00:00:00Z',
    });

    expect(await service.getTrainingPosition('bank:bank-1:all')).toBeNull();

    await service.saveTrainingPosition('bank:bank-1:all', 34);
    await service.saveTrainingPosition('bank:bank-1:type:0', 5);
    await service.saveTrainingPosition('bank:bank-1:kp:kp-1', 12);

    expect(await service.getTrainingPosition('bank:bank-1:all')).toBe(34);
    expect(await service.getTrainingPosition('bank:bank-1:type:0')).toBe(5);
    expect(await service.getTrainingPosition('bank:bank-1:kp:kp-1')).toBe(12);

    // Switching user or tenant isolates training positions
    await offlineDb.meta.put({
      key: 'activeUser',
      value: { tenantId: 'tenant-a', userId: 'user-2', savedAt: '2026-07-01T00:01:00Z' },
      updatedAt: '2026-07-01T00:01:00Z',
    });
    expect(await service.getTrainingPosition('bank:bank-1:all')).toBeNull();

    await service.saveTrainingPosition('bank:bank-1:all', 7);
    expect(await service.getTrainingPosition('bank:bank-1:all')).toBe(7);

    // Switching back to user-1 restores user-1's position
    await offlineDb.meta.put({
      key: 'activeUser',
      value: { tenantId: 'tenant-a', userId: 'user-1', savedAt: '2026-07-01T00:02:00Z' },
      updatedAt: '2026-07-01T00:02:00Z',
    });
    expect(await service.getTrainingPosition('bank:bank-1:all')).toBe(34);
  });

  it('never persists training positions for favorites or mistakes while keeping question-bank positions', () => {
    expect(
      buildTrainingPositionKey({ source: TrainingSource.QuestionBank, questionBankId: bankId }),
    ).toBe(`bank:${bankId}:all`);
    expect(
      buildTrainingPositionKey({
        source: TrainingSource.QuestionBank,
        questionBankId: bankId,
        knowledgePointId: kpRootId,
      }),
    ).toBe(`bank:${bankId}:kp:${kpRootId}`);

    expect(buildTrainingPositionKey({ source: TrainingSource.Favorite })).toBeUndefined();
    expect(buildTrainingPositionKey({ source: TrainingSource.Mistake })).toBeUndefined();
  });

  it('syncs user practice package banks/knowledge points and supports offline pruned trees and subtree filtering for favorites and mistakes', async () => {
    const bank2Id = 'bank-2';
    const kpBank2Id = 'kp-bank2';

    offlinePracticeServiceSpy.getUserPracticePackage.and.returnValue(
      of({
        favorites: [
          {
            id: 'fav-1',
            questionId: 'q-1',
            questionBankId: bankId,
            questionBankTitle: '数据结构题库',
            questionContent: '单链表逆置',
            questionType: 0,
            knowledgePointIds: [kpRootId, kpChildId],
            knowledgePoints: ['线性表', '链表'],
            creationTime: '2026-07-01T10:00:00Z',
          },
          {
            id: 'fav-2',
            questionId: 'q-3',
            questionBankId: bankId,
            questionBankTitle: '数据结构题库',
            questionContent: '未绑定知识点的题目',
            questionType: 0,
            knowledgePointIds: [],
            knowledgePoints: [],
            creationTime: '2026-07-01T11:00:00Z',
          },
        ],
        mistakes: [
          {
            id: 'm-1',
            questionId: 'q-1',
            questionBankId: bankId,
            questionBankTitle: '数据结构题库',
            questionContent: '单链表逆置',
            questionType: 0,
            errorCount: 2,
            knowledgePointIds: [kpRootId, kpChildId],
            knowledgePoints: ['线性表', '链表'],
            creationTime: '2026-07-01T10:00:00Z',
          },
          {
            id: 'm-2',
            questionId: 'q-21',
            questionBankId: bank2Id,
            questionBankTitle: '操作系统题库',
            questionContent: '进程调度算法',
            questionType: 1,
            errorCount: 3,
            knowledgePointIds: [kpBank2Id],
            knowledgePoints: ['进程管理'],
            creationTime: '2026-07-01T12:00:00Z',
          },
        ],
        questions: [
          {
            id: 'q-1',
            questionBankId: bankId,
            questionType: 0,
            content: '单链表逆置',
            knowledgePointIds: [kpRootId, kpChildId],
            knowledgePoints: ['线性表', '链表'],
            options: [],
          },
          {
            id: 'q-3',
            questionBankId: bankId,
            questionType: 0,
            content: '未绑定知识点的题目',
            knowledgePointIds: [],
            knowledgePoints: [],
            options: [],
          },
          {
            id: 'q-21',
            questionBankId: bank2Id,
            questionType: 1,
            content: '进程调度算法',
            knowledgePointIds: [kpBank2Id],
            knowledgePoints: ['进程管理'],
            options: [],
          },
        ],
        trainings: [],
        questionBanks: [
          { id: bankId, title: '数据结构题库', contentVersion: 3 },
          { id: bank2Id, title: '操作系统题库', contentVersion: 1 },
        ],
        knowledgePoints: [
          { id: kpRootId, questionBankId: bankId, name: '线性表', order: 0 },
          { id: kpChildId, questionBankId: bankId, parentId: kpRootId, name: '链表', order: 1 },
          { id: kpEmptyId, questionBankId: bankId, name: '空知识点', order: 2 },
          { id: kpBank2Id, questionBankId: bank2Id, name: '进程管理', order: 0 },
        ],
      }),
    );

    await service.syncUserPracticePackage();

    connectivityStub.isOffline = true;

    // Undownloaded banks from user package must NOT appear as downloaded in /question-banks
    const downloadedBanks = await service.getQuestionBanks({ skipCount: 0, maxResultCount: 10 });
    expect(downloadedBanks.totalCount).toBe(0);
    await expectAsync(service.getQuestionBankDetail(bankId)).toBeRejected();
    expect(await service.getQuestionBankTitle(bankId)).toBe('数据结构题库');

    // Bank summaries & counts
    const favBanks = await service.getFavoriteQuestionBanks();
    expect(favBanks).toEqual([{ id: bankId, title: '数据结构题库', questionCount: 2 }]);
    expect(await service.getFavoriteCount(bankId)).toBe(2);
    expect(await service.getFavoriteCount(bank2Id)).toBe(0);

    const mistakeBanks = await service.getMistakeQuestionBanks();
    expect(mistakeBanks.length).toBe(2);
    expect(mistakeBanks.find(b => b.id === bankId)?.questionCount).toBe(1);
    expect(mistakeBanks.find(b => b.id === bank2Id)?.questionCount).toBe(1);
    expect(await service.getMistakeCount(bankId)).toBe(1);

    // Pruned knowledge point trees exclude empty kpEmptyId and deduplicate q-1
    const favTree = await service.getFavoriteKnowledgePoints(bankId);
    expect(favTree.length).toBe(1);
    expect(favTree[0].id).toBe(kpRootId);
    expect(favTree[0].questionCount).toBe(1);
    expect(favTree[0].children.length).toBe(1);
    expect(favTree[0].children[0].id).toBe(kpChildId);
    expect(favTree[0].children[0].questionCount).toBe(1);

    const mistakeTree = await service.getMistakeKnowledgePoints(bankId);
    expect(mistakeTree.length).toBe(1);
    expect(mistakeTree[0].questionCount).toBe(1);

    // List filtering by bank + parent KP subtree
    const favByKp = await service.getFavoritesList({
      questionBankId: bankId,
      knowledgePointId: kpRootId,
      skipCount: 0,
      maxResultCount: 10,
    });
    expect(favByKp.totalCount).toBe(1);
    expect(favByKp.items?.[0].questionId).toBe('q-1');
    expect(favByKp.items?.[0].knowledgePoints).toEqual(['线性表', '链表']);

    const mistakeByKp = await service.getMistakesList({
      questionBankId: bankId,
      knowledgePointId: kpRootId,
      skipCount: 0,
      maxResultCount: 10,
    });
    expect(mistakeByKp.totalCount).toBe(1);
    expect(mistakeByKp.items?.[0].questionId).toBe('q-1');

    // Question IDs offline for favorites & mistakes with KP subtree
    const favIds = await service.getQuestionIds({
      isFavorite: true,
      questionBankId: bankId,
      knowledgePointId: kpRootId,
    });
    expect(favIds).toEqual(['q-1']);

    const mistakeIds = await service.getQuestionIds({
      isFavorite: false,
      isMistake: true,
      questionBankId: bank2Id,
      knowledgePointId: kpBank2Id,
    });
    expect(mistakeIds).toEqual(['q-21']);
  });
});
