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
      'getTrainingPosition',
      'saveTrainingPosition',
    ]);
    routerSpy = jasmine.createSpyObj<Router>('Router', ['navigate']);
    localizationSpy = jasmine.createSpyObj<LocalizationService>(
      'LocalizationService',
      ['instant', 'get'],
      { currentLang: 'zh-Hans', languageChange$: of('zh-Hans') },
    );
    localizationSpy.instant.and.callFake((key: string) =>
      key === '::QuestionType:0' ? '单选题' : key,
    );
    localizationSpy.get.and.callFake((key: string) => of(key));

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
    practiceDataSpy.getTrainingPosition.and.resolveTo(null);
    practiceDataSpy.saveTrainingPosition.and.resolveTo();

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
    return { fixture, component: fixture.componentInstance };
  }

  it('passes knowledgePointId to getQuestionIds, sets title to 题库标题 · 知识点名称, and uses kp-scoped positionKey', async () => {
    const { component } = setup({ knowledgePointId: 'kp-child' });

    await component.ngOnInit();

    expect(practiceDataSpy.getQuestionIds).toHaveBeenCalledWith({
      questionBankId: 'bank-1',
      questionType: undefined,
      knowledgePointId: 'kp-child',
      isFavorite: false,
    });
    expect(component.trainConfig.title).toBe('数据结构题库 · 链表');
    expect(component.trainConfig.positionKey).toBe('bank:bank-1:kp:kp-child');
  });

  it('handles type="0" cleanly, formats title as 题库标题 · 题型名称, and uses type-scoped positionKey', async () => {
    const { component } = setup({ type: '0' });

    await component.ngOnInit();

    expect(practiceDataSpy.getQuestionIds).toHaveBeenCalledWith({
      questionBankId: 'bank-1',
      questionType: 0,
      knowledgePointId: undefined,
      isFavorite: false,
    });
    expect(component.trainConfig.title).toBe('数据结构题库 · 单选题');
    expect(component.trainConfig.positionKey).toBe('bank:bank-1:type:0');
  });

  it('uses plain 题库标题 and full-bank positionKey for 全量练习', async () => {
    const { component } = setup({});

    await component.ngOnInit();

    expect(component.trainConfig.title).toBe('数据结构题库');
    expect(component.trainConfig.positionKey).toBe('bank:bank-1:all');
  });

  it('ignores URL mode queryParam and does not write mode back to URL when switching mode in <app-train>', async () => {
    const { fixture, component } = setup({ mode: '1' });

    await component.ngOnInit();
    await fixture.whenStable();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    practiceDataSpy.getQuestionIds.calls.reset();
    practiceDataSpy.getTrainings.calls.reset();

    const host = fixture.nativeElement as HTMLElement;
    const practiceBtn = Array.from(host.querySelectorAll('.card-header button')).find(btn =>
      btn.textContent?.includes('练题'),
    ) as HTMLButtonElement | undefined;
    const memorizeBtn = Array.from(host.querySelectorAll('.card-header button')).find(btn =>
      btn.textContent?.includes('背题'),
    ) as HTMLButtonElement | undefined;
    expect(practiceBtn?.classList.contains('btn-primary')).toBeTrue();
    expect(memorizeBtn).toBeTruthy();

    memorizeBtn!.click();
    fixture.detectChanges();

    expect(routerSpy.navigate).not.toHaveBeenCalled();
    expect(memorizeBtn!.classList.contains('btn-primary')).toBeTrue();
    expect(practiceDataSpy.getQuestionIds).not.toHaveBeenCalled();
    expect(practiceDataSpy.getTrainings).not.toHaveBeenCalled();
  });
});
