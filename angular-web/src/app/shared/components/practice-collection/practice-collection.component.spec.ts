import { LocalizationService } from '@abp/ng.core';
import { ToasterService } from '@abp/ng.theme.shared';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router } from '@angular/router';
import { OptionService } from '@proxy/controllers';
import {
  PracticeQuestionBankSummaryDto,
  QuestionBankKnowledgePointNodeDto,
} from '@proxy/question-management/question-banks/models';
import { BehaviorSubject, of } from 'rxjs';
import { PracticeDataService } from '../../../offline/practice-data.service';
import { ServerConnectivityService } from '../../../offline/server-connectivity.service';
import { PracticeCollectionComponent } from './practice-collection.component';

describe('PracticeCollectionComponent', () => {
  let practiceDataSpy: jasmine.SpyObj<PracticeDataService>;
  let optionServiceSpy: jasmine.SpyObj<OptionService>;
  let routerSpy: jasmine.SpyObj<Router>;
  let toasterSpy: jasmine.SpyObj<ToasterService>;
  let isOfflineSubject: BehaviorSubject<boolean>;

  const bank1: PracticeQuestionBankSummaryDto = {
    id: 'bank-1',
    title: '数据结构题库',
    questionCount: 2,
  };
  const bank2: PracticeQuestionBankSummaryDto = {
    id: 'bank-2',
    title: '操作系统题库',
    questionCount: 1,
  };
  const sampleTree: QuestionBankKnowledgePointNodeDto[] = [
    {
      id: 'kp-1',
      name: '线性表',
      questionCount: 2,
      trainedCount: 0,
      children: [
        {
          id: 'kp-1-1',
          parentId: 'kp-1',
          name: '链表',
          questionCount: 1,
          trainedCount: 0,
          children: [],
        },
      ],
    },
  ];

  async function setup(routeParams: Record<string, string> = {}) {
    practiceDataSpy = jasmine.createSpyObj<PracticeDataService>('PracticeDataService', [
      'getQuestionBankDetail',
      'getFavoriteQuestionBanks',
      'getMistakeQuestionBanks',
      'getFavoriteKnowledgePoints',
      'getMistakeKnowledgePoints',
      'getFavoritesList',
      'getMistakesList',
      'syncUserPracticePackage',
    ]);
    optionServiceSpy = jasmine.createSpyObj<OptionService>('OptionService', ['getQuestionTypes']);
    routerSpy = jasmine.createSpyObj<Router>('Router', ['navigate']);
    toasterSpy = jasmine.createSpyObj<ToasterService>('ToasterService', [
      'success',
      'info',
      'error',
    ]);
    isOfflineSubject = new BehaviorSubject<boolean>(false);

    optionServiceSpy.getQuestionTypes.and.returnValue(of({ 0: 'Single', 1: 'Multi' }));
    practiceDataSpy.getQuestionBankDetail.and.resolveTo({
      detail: { title: '数据结构题库', remark: '', contentVersion: 1 },
      questionTypes: [0, 1],
    });
    practiceDataSpy.getFavoriteQuestionBanks.and.resolveTo([bank1, bank2]);
    practiceDataSpy.getMistakeQuestionBanks.and.resolveTo([bank1, bank2]);
    practiceDataSpy.getFavoriteKnowledgePoints.and.resolveTo(sampleTree);
    practiceDataSpy.getMistakeKnowledgePoints.and.resolveTo(sampleTree);
    practiceDataSpy.getFavoritesList.and.resolveTo({
      totalCount: 2,
      items: [
        {
          id: 'fav-1',
          questionId: 'q-1',
          questionBankId: bank1.id,
          questionBankTitle: bank1.title,
          questionContent: '单链表逆置',
          questionType: 0,
          knowledgePointIds: ['kp-1', 'kp-1-1'],
          knowledgePoints: ['线性表', '链表'],
          creationTime: '2026-07-01T10:00:00Z',
        },
      ],
    });
    practiceDataSpy.getMistakesList.and.resolveTo({
      totalCount: 1,
      items: [
        {
          id: 'm-1',
          questionId: 'q-1',
          questionBankId: bank1.id,
          questionBankTitle: bank1.title,
          questionContent: '单链表逆置',
          questionType: 0,
          errorCount: 2,
          knowledgePointIds: ['kp-1'],
          knowledgePoints: ['线性表'],
          creationTime: '2026-07-01T10:00:00Z',
        },
      ],
    });

    const localizationStub = {
      instant: (key: string) => key,
      get: (key: string) => of(key),
      currentLang: 'zh-Hans',
      languageChange$: of('zh-Hans'),
    };

    await TestBed.configureTestingModule({
      imports: [PracticeCollectionComponent],
      providers: [
        { provide: PracticeDataService, useValue: practiceDataSpy },
        { provide: OptionService, useValue: optionServiceSpy },
        { provide: Router, useValue: routerSpy },
        { provide: ToasterService, useValue: toasterSpy },
        {
          provide: ActivatedRoute,
          useValue: {
            params: of(routeParams),
            queryParams: of({}),
            snapshot: { params: routeParams, queryParams: {} },
          },
        },
        {
          provide: ServerConnectivityService,
          useValue: {
            isOffline$: isOfflineSubject.asObservable(),
            get isOffline() {
              return isOfflineSubject.value;
            },
          },
        },
        { provide: LocalizationService, useValue: localizationStub },
      ],
    }).compileComponents();
  }

  it('supports cross-bank switcher, loads pruned knowledge-point tree on bank selection, and navigates to KP training', async () => {
    await setup();
    const fixture = TestBed.createComponent(PracticeCollectionComponent);
    const component = fixture.componentInstance;
    component.mode = 'favorites';

    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const initialText = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(initialText).toContain('全部 (3)');
    expect(initialText).toContain('数据结构题库 (2)');
    expect(initialText).toContain('操作系统题库 (1)');
    expect(component.selectedQuestionBankId).toBeUndefined();
    expect(component.knowledgePoints).toEqual([]);

    await component.selectQuestionBank(bank1.id);
    fixture.detectChanges();

    expect(practiceDataSpy.getFavoriteKnowledgePoints).toHaveBeenCalledWith(bank1.id);
    const bankText = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(bankText).toContain('按知识点练习');
    expect(bankText).toContain('线性表');
    expect(bankText).toContain('2 题');

    component.startByKnowledgePoint(sampleTree[0]);
    expect(routerSpy.navigate).toHaveBeenCalledWith(['/my/favorites/train'], {
      queryParams: {
        questionBankId: bank1.id,
        knowledgePointId: 'kp-1',
        knowledgePointName: '线性表',
        returnUrl: '/my/favorites',
      },
    });
  });

  it('locks into bank-scoped mode when opened from /question-banks/:id/mistakes and returns to bank detail', async () => {
    await setup({ id: bank1.id });
    const fixture = TestBed.createComponent(PracticeCollectionComponent);
    const component = fixture.componentInstance;
    component.mode = 'mistakes';

    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(component.isBankScopedRoute).toBeTrue();
    expect(component.selectedQuestionBankId).toBe(bank1.id);
    expect(practiceDataSpy.getMistakeKnowledgePoints).toHaveBeenCalledWith(bank1.id);

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('数据结构题库');
    expect(text).not.toContain('全部 (');

    component.startTraining();
    expect(routerSpy.navigate).toHaveBeenCalledWith(['/my/mistakes/train'], {
      queryParams: {
        questionBankId: bank1.id,
        returnUrl: `/question-banks/${bank1.id}/mistakes`,
      },
    });

    component.goBackToBank();
    expect(routerSpy.navigate).toHaveBeenCalledWith([`/question-banks/${bank1.id}`]);
  });
});
