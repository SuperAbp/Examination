import { LocalizationService } from '@abp/ng.core';
import { ToasterService } from '@abp/ng.theme.shared';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router } from '@angular/router';
import { QuestionBankKnowledgePointNodeDto } from '@proxy/question-management/question-banks/models';
import { BehaviorSubject, of } from 'rxjs';
import { PracticeDataService } from '../../offline/practice-data.service';
import { ServerConnectivityService } from '../../offline/server-connectivity.service';
import { QuestionBanksDetailComponent } from './detail.component';

describe('QuestionBanksDetailComponent', () => {
  let practiceDataSpy: jasmine.SpyObj<PracticeDataService>;
  let routerSpy: jasmine.SpyObj<Router>;
  let toasterSpy: jasmine.SpyObj<ToasterService>;
  let isOfflineSubject: BehaviorSubject<boolean>;

  const bankId = 'bank-1';
  const sampleTree: QuestionBankKnowledgePointNodeDto[] = [
    {
      id: 'kp-1',
      name: '线性表',
      questionCount: 2,
      trainedCount: 1,
      children: [
        {
          id: 'kp-1-1',
          parentId: 'kp-1',
          name: '链表',
          questionCount: 1,
          trainedCount: 1,
          children: [],
        },
      ],
    },
    {
      id: 'kp-empty',
      name: '空知识点',
      questionCount: 0,
      trainedCount: 0,
      children: [],
    },
  ];

  function createComponent(
    knowledgePoints: QuestionBankKnowledgePointNodeDto[] = sampleTree,
    favoriteCount = 3,
    mistakeCount = 0,
  ) {
    practiceDataSpy.getQuestionBankDetail.and.resolveTo({
      detail: { title: '数据结构题库', remark: '简介', contentVersion: 2 },
      questionTypes: [0, 1],
    });
    practiceDataSpy.getQuestionBankKnowledgePoints.and.resolveTo(knowledgePoints);
    practiceDataSpy.getFavoriteCount.and.resolveTo(favoriteCount);
    practiceDataSpy.getMistakeCount.and.resolveTo(mistakeCount);
    practiceDataSpy.getQuestionBankCacheStatus.and.resolveTo({
      downloaded: false,
      hasUpdate: false,
    });

    const fixture = TestBed.createComponent(QuestionBanksDetailComponent);
    return fixture;
  }

  beforeEach(async () => {
    practiceDataSpy = jasmine.createSpyObj<PracticeDataService>('PracticeDataService', [
      'getQuestionBankDetail',
      'getQuestionBankKnowledgePoints',
      'getFavoriteCount',
      'getMistakeCount',
      'getQuestionBankCacheStatus',
      'downloadQuestionBank',
      'clearQuestionBankCache',
    ]);
    routerSpy = jasmine.createSpyObj<Router>('Router', ['navigate']);
    toasterSpy = jasmine.createSpyObj<ToasterService>('ToasterService', [
      'success',
      'info',
      'error',
    ]);
    isOfflineSubject = new BehaviorSubject<boolean>(false);

    const localizationStub = {
      instant: (key: string) => key,
      get: (key: string) => of(key),
      currentLang: 'zh-Hans',
      languageChange$: of('zh-Hans'),
    };

    await TestBed.configureTestingModule({
      imports: [QuestionBanksDetailComponent],
      providers: [
        { provide: PracticeDataService, useValue: practiceDataSpy },
        { provide: Router, useValue: routerSpy },
        { provide: ToasterService, useValue: toasterSpy },
        {
          provide: ActivatedRoute,
          useValue: { params: of({ id: bankId }) },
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
  });

  it('renders 全量练习 without pre-entry mode toggle and navigates to 练题模式 by default for 全量练习, 题型练习, and 知识点专项练习', async () => {
    const fixture = createComponent(sampleTree);
    const component = fixture.componentInstance;

    await component.ngOnInit();
    fixture.detectChanges();

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('全量练习');
    expect(text).not.toContain('自由练习');
    expect(text).not.toContain('练习模式');
    expect(text).not.toContain('背题模式');
    expect(text).toContain('知识点专项练习');
    expect(text).toContain('线性表');
    // Level-1 root is collapsed by default so child node is hidden
    expect(text).not.toContain('链表');
    expect(text).toContain('1 / 2');
    expect(text).toContain('0 题');

    component.startFull();
    expect(routerSpy.navigate).toHaveBeenCalledWith([`/question-banks/${bankId}/train`]);

    component.startByType(0);
    expect(routerSpy.navigate).toHaveBeenCalledWith([`/question-banks/${bankId}/train`], {
      queryParams: { type: 0 },
    });

    component.startByKnowledgePoint(sampleTree[0].children[0]);
    expect(routerSpy.navigate).toHaveBeenCalledWith([`/question-banks/${bankId}/train`], {
      queryParams: { knowledgePointId: 'kp-1-1', knowledgePointName: '链表' },
    });

    // Clicking a 0-question knowledge point does not navigate
    routerSpy.navigate.calls.reset();
    component.startByKnowledgePoint(sampleTree[1]);
    expect(routerSpy.navigate).not.toHaveBeenCalled();

    // Expanding level-1 root shows child node; collapsing hides it again
    component.toggleKnowledgePoint('kp-1');
    fixture.detectChanges();
    const expandedText = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(expandedText).toContain('链表');

    component.toggleKnowledgePoint('kp-1');
    fixture.detectChanges();
    const collapsedText = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(collapsedText).not.toContain('链表');
  });

  it('hides 知识点专项练习 section when the bank has no knowledge points', async () => {
    const fixture = createComponent([]);
    const component = fixture.componentInstance;

    await component.ngOnInit();
    fixture.detectChanges();

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).not.toContain('知识点专项练习');
  });

  it('displays 本库收藏 and 本库错题 entries with counts, disables 0-item entry, and navigates for non-empty entry', async () => {
    const fixture = createComponent(sampleTree, 3, 0);
    const component = fixture.componentInstance;

    await component.ngOnInit();
    fixture.detectChanges();

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('本库收藏');
    expect(text).toContain('3 题');
    expect(text).toContain('本库错题');
    expect(text).toContain('0 题');

    component.openBankFavorites();
    expect(routerSpy.navigate).toHaveBeenCalledWith([`/question-banks/${bankId}/favorites`]);

    routerSpy.navigate.calls.reset();
    component.openBankMistakes();
    expect(routerSpy.navigate).not.toHaveBeenCalled();
  });
});
