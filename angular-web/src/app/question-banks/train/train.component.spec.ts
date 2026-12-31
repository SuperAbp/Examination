import { LocalizationService } from '@abp/ng.core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router } from '@angular/router';
import { ToasterService } from '@abp/ng.theme.shared';
import { of } from 'rxjs';
import { PracticeDataService } from '../../offline/practice-data.service';
import { QuestionBanksTrainComponent } from './train.component';

describe('QuestionBanksTrainComponent', () => {
  let practiceDataSpy: jasmine.SpyObj<PracticeDataService>;
  let routerSpy: jasmine.SpyObj<Router>;
  let localizationSpy: jasmine.SpyObj<LocalizationService>;

  function setup(queryParams: Record<string, string>) {
    TestBed.resetTestingModule();
    practiceDataSpy = jasmine.createSpyObj<PracticeDataService>('PracticeDataService', [
      'getQuestionBankDetail',
      'getQuestionBankKnowledgePoints',
      'getQuestionIds',
      'getTrainings',
      'getQuestionDetail',
      'isFavorite',
    ]);
    routerSpy = jasmine.createSpyObj<Router>('Router', ['navigate']);
    localizationSpy = jasmine.createSpyObj<LocalizationService>('LocalizationService', ['instant']);
    localizationSpy.instant.and.callFake((key: string) =>
      key === '::QuestionType:0' ? '单选题' : key,
    );

    practiceDataSpy.getQuestionBankDetail.and.resolveTo({
      detail: { title: '数据结构题库', contentVersion: 1 },
      questionTypes: [0, 1],
    });
    practiceDataSpy.getQuestionBankKnowledgePoints.and.resolveTo([
      {
        id: 'kp-root',
        name: '线性表',
        questionCount: 2,
        trainedCount: 0,
        children: [
          {
            id: 'kp-child',
            parentId: 'kp-root',
            name: '链表',
            questionCount: 1,
            trainedCount: 0,
            children: [],
          },
        ],
      },
    ]);
    practiceDataSpy.getQuestionIds.and.resolveTo(['q-1']);
    practiceDataSpy.getTrainings.and.resolveTo({ items: [] });
    practiceDataSpy.getQuestionDetail.and.resolveTo({
      id: 'q-1',
      questionBankId: 'bank-1',
      questionType: 0,
      content: '题目1',
      knowledgePoints: ['链表'],
      options: [],
    });
    practiceDataSpy.isFavorite.and.resolveTo(false);

    TestBed.configureTestingModule({
      imports: [QuestionBanksTrainComponent],
      providers: [
        { provide: PracticeDataService, useValue: practiceDataSpy },
        { provide: Router, useValue: routerSpy },
        { provide: ToasterService, useValue: jasmine.createSpyObj('ToasterService', ['warn']) },
        { provide: LocalizationService, useValue: localizationSpy },
        {
          provide: ActivatedRoute,
          useValue: {
            params: of({ id: 'bank-1' }),
            queryParams: of(queryParams),
          },
        },
      ],
    });

    const fixture = TestBed.createComponent(QuestionBanksTrainComponent);
    return fixture.componentInstance;
  }

  it('passes knowledgePointId to getQuestionIds and sets title to 题库标题 · 知识点名称 (resolving name when absent from queryParams)', async () => {
    const component = setup({ mode: '0', knowledgePointId: 'kp-child' });

    await component.ngOnInit();

    expect(practiceDataSpy.getQuestionIds).toHaveBeenCalledWith({
      questionBankId: 'bank-1',
      questionType: undefined,
      knowledgePointId: 'kp-child',
      isFavorite: false,
    });
    expect(component.trainConfig.title).toBe('数据结构题库 · 链表');
    expect(component.trainConfig.mode).toBe(0);
  });

  it('handles type="0" cleanly and formats title as 题库标题 · 题型名称', async () => {
    const component = setup({ mode: '1', type: '0' });

    await component.ngOnInit();

    expect(practiceDataSpy.getQuestionIds).toHaveBeenCalledWith({
      questionBankId: 'bank-1',
      questionType: 0,
      knowledgePointId: undefined,
      isFavorite: false,
    });
    expect(component.trainConfig.title).toBe('数据结构题库 · 单选题');
    expect(component.trainConfig.mode).toBe(1);
  });

  it('uses plain 题库标题 for full practice', async () => {
    const component = setup({ mode: '0' });

    await component.ngOnInit();

    expect(component.trainConfig.title).toBe('数据结构题库');
  });
});
