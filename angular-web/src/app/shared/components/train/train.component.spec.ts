import { LocalizationService } from '@abp/ng.core';
import { ToasterService } from '@abp/ng.theme.shared';
import { SimpleChange } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { NgbOffcanvas } from '@ng-bootstrap/ng-bootstrap';
import { of } from 'rxjs';
import { PracticeDataService } from '../../../offline/practice-data.service';
import { TrainComponent } from './train.component';

describe('TrainComponent', () => {
  let practiceDataSpy: jasmine.SpyObj<PracticeDataService>;

  beforeEach(async () => {
    practiceDataSpy = jasmine.createSpyObj<PracticeDataService>('PracticeDataService', [
      'getQuestionDetail',
      'isFavorite',
      'saveTrainingAnswer',
      'toggleFavorite',
      'getTrainingPosition',
      'saveTrainingPosition',
    ]);
    practiceDataSpy.getQuestionDetail.and.callFake(async (id: string) => ({
      id,
      questionBankId: 'bank-1',
      questionType: 0,
      content: `题干-${id}`,
      analysis: `解析-${id}`,
      knowledgePoints: ['线性表', '链表'],
      options: [
        { id: `${id}-opt-1`, content: '选项A', right: true, sort: 0 },
        { id: `${id}-opt-2`, content: '选项B', right: false, sort: 1 },
      ],
    }));
    practiceDataSpy.isFavorite.and.resolveTo(false);
    practiceDataSpy.getTrainingPosition.and.resolveTo(null);
    practiceDataSpy.saveTrainingPosition.and.resolveTo();

    const localizationStub = {
      instant: (key: string) => key,
      get: (key: string) => of(key),
      currentLang: 'zh-Hans',
      languageChange$: of('zh-Hans'),
    };

    await TestBed.configureTestingModule({
      imports: [TrainComponent],
      providers: [
        { provide: PracticeDataService, useValue: practiceDataSpy },
        { provide: ToasterService, useValue: jasmine.createSpyObj('ToasterService', ['warn']) },
        { provide: NgbOffcanvas, useValue: jasmine.createSpyObj('NgbOffcanvas', ['open']) },
        { provide: LocalizationService, useValue: localizationStub },
      ],
    }).compileComponents();
  });

  it('resumes at saved training position index regardless of trainingRecords timestamps and renders knowledge point badges', async () => {
    practiceDataSpy.getTrainingPosition.and.resolveTo(2);

    const fixture = TestBed.createComponent(TrainComponent);
    const component = fixture.componentInstance;

    component.config = {
      title: '数据结构 · 链表',
      trainingSource: 1,
      positionKey: 'bank:bank-1:kp:kp-1',
    };
    component.questionIds = ['q-1', 'q-2', 'q-3'];
    component.trainingRecords = [
      {
        id: 't-1',
        questionId: 'q-1',
        questionBankId: 'bank-1',
        trainingSource: 1,
        right: true,
        updatedAt: '2026-07-01T10:00:00Z',
      },
      {
        id: 't-2',
        questionId: 'q-2',
        questionBankId: 'bank-1',
        trainingSource: 1,
        right: false,
        updatedAt: '2026-07-05T10:00:00.000Z',
      },
      {
        id: 't-other',
        questionId: 'q-other',
        questionBankId: 'bank-1',
        trainingSource: 1,
        right: true,
        updatedAt: '2026-07-06T10:00:00.000Z',
      },
    ];

    component.ngOnChanges({
      trainingRecords: new SimpleChange([], component.trainingRecords, true),
      questionIds: new SimpleChange([], component.questionIds, true),
    });

    await fixture.whenStable();
    fixture.detectChanges();

    expect(practiceDataSpy.getTrainingPosition).toHaveBeenCalledWith('bank:bank-1:kp:kp-1');
    // Must resume at saved index 2 (q-3), NOT q-2 from trainingRecords
    expect(component.selectedQuestionId).toBe('q-3');
    // Stats should only count questions within the active subset (q-other excluded)
    expect(component.getCorrectQuestionIds().size).toBe(1);
    expect(component.getIncorrectQuestionIds().size).toBe(1);

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('线性表');
    expect(text).toContain('链表');
  });

  it('starts from index 0 when no saved training position exists even if trainingRecords exist', async () => {
    practiceDataSpy.getTrainingPosition.and.resolveTo(null);

    const fixture = TestBed.createComponent(TrainComponent);
    const component = fixture.componentInstance;

    component.config = {
      title: '数据结构',
      trainingSource: 1,
      positionKey: 'bank:bank-1:all',
    };
    component.questionIds = ['q-1', 'q-2', 'q-3'];
    component.trainingRecords = [
      {
        id: 't-2',
        questionId: 'q-2',
        questionBankId: 'bank-1',
        trainingSource: 1,
        right: true,
        updatedAt: '2026-07-05T10:00:00.000Z',
      },
    ];

    component.ngOnChanges({
      trainingRecords: new SimpleChange([], component.trainingRecords, true),
      questionIds: new SimpleChange([], component.questionIds, true),
    });

    await fixture.whenStable();
    fixture.detectChanges();

    expect(component.selectedQuestionId).toBe('q-1');
  });

  it('clamps saved training position index to the last question when out of bounds', async () => {
    practiceDataSpy.getTrainingPosition.and.resolveTo(99);

    const fixture = TestBed.createComponent(TrainComponent);
    const component = fixture.componentInstance;

    component.config = {
      title: '数据结构',
      trainingSource: 1,
      positionKey: 'bank:bank-1:all',
    };
    component.questionIds = ['q-1', 'q-2', 'q-3'];
    component.trainingRecords = [];

    component.ngOnChanges({
      questionIds: new SimpleChange([], component.questionIds, true),
    });

    await fixture.whenStable();
    fixture.detectChanges();

    expect(component.selectedQuestionId).toBe('q-3');
  });

  it('saves training position immediately on next, prev, and question jump in both Practice and Memorize modes', async () => {
    const fixture = TestBed.createComponent(TrainComponent);
    const component = fixture.componentInstance;

    component.config = {
      title: '数据结构',
      trainingSource: 1,
      positionKey: 'bank:bank-1:all',
    };
    component.questionIds = ['q-1', 'q-2', 'q-3'];
    component.trainingRecords = [];

    component.ngOnChanges({
      questionIds: new SimpleChange([], component.questionIds, true),
    });

    await fixture.whenStable();
    fixture.detectChanges();
    expect(practiceDataSpy.saveTrainingPosition).not.toHaveBeenCalled();

    // Navigate via next() in Practice mode
    component.next();
    await fixture.whenStable();
    expect(practiceDataSpy.saveTrainingPosition).toHaveBeenCalledWith('bank:bank-1:all', 1);

    // Switch to Memorize mode and jump to index 2
    component.setMode(1);
    await component.onQuestionNumberSelected('q-3');
    expect(practiceDataSpy.saveTrainingPosition).toHaveBeenCalledWith('bank:bank-1:all', 2);

    // Navigate via prev() in Memorize mode
    component.prev();
    await fixture.whenStable();
    expect(practiceDataSpy.saveTrainingPosition).toHaveBeenCalledWith('bank:bank-1:all', 1);
  });

  it('does not read or write training position when positionKey is omitted', async () => {
    const fixture = TestBed.createComponent(TrainComponent);
    const component = fixture.componentInstance;

    component.config = {
      title: '我的收藏',
      trainingSource: 2,
    };
    component.questionIds = ['q-1', 'q-2'];
    component.trainingRecords = [];

    component.ngOnChanges({
      questionIds: new SimpleChange([], component.questionIds, true),
    });

    await fixture.whenStable();
    fixture.detectChanges();

    expect(practiceDataSpy.getTrainingPosition).not.toHaveBeenCalled();
    expect(component.selectedQuestionId).toBe('q-1');

    component.next();
    await fixture.whenStable();
    expect(practiceDataSpy.saveTrainingPosition).not.toHaveBeenCalled();
  });

  it('switches from 练题模式 to 背题模式 in header: stays on current question, shows analysis without saving record, and hides card/mobile stats', async () => {
    const fixture = TestBed.createComponent(TrainComponent);
    const component = fixture.componentInstance;

    component.config = {
      title: '数据结构 · 链表',
      trainingSource: 1,
      positionKey: 'bank:bank-1:kp:kp-1',
    };
    component.questionIds = ['q-1', 'q-2'];
    component.trainingRecords = [
      {
        id: 't-1',
        questionId: 'q-1',
        questionBankId: 'bank-1',
        trainingSource: 1,
        right: true,
        updatedAt: '2026-07-01T10:00:00Z',
      },
    ];

    component.ngOnChanges({
      config: new SimpleChange(undefined, component.config, true),
      trainingRecords: new SimpleChange([], component.trainingRecords, true),
      questionIds: new SimpleChange([], component.questionIds, true),
    });

    await fixture.whenStable();
    fixture.detectChanges();

    // Move to q-2 (unsubmitted)
    await component.onQuestionNumberSelected('q-2');
    fixture.detectChanges();

    const host = fixture.nativeElement as HTMLElement;
    expect(component.selectedQuestionId).toBe('q-2');
    expect(host.textContent).not.toContain('解析-q-2');
    expect(host.querySelector('.mobile-status-bar .stats-info')).not.toBeNull();
    expect(component.getCorrectQuestionIds().size).toBe(1);

    const memorizeBtn = Array.from(host.querySelectorAll('.card-header button')).find(btn =>
      btn.textContent?.includes('背题'),
    ) as HTMLButtonElement | undefined;
    expect(memorizeBtn).toBeTruthy();

    memorizeBtn!.click();
    fixture.detectChanges();

    expect(component.selectedQuestionId).toBe('q-2');
    expect(component.isOptionDisabled()).toBeTrue();
    expect(host.textContent).toContain('解析-q-2');
    expect(practiceDataSpy.saveTrainingAnswer).not.toHaveBeenCalled();
    expect(component.getCorrectQuestionIds().size).toBe(0);
    expect(component.getIncorrectQuestionIds().size).toBe(0);
    expect(host.querySelector('.mobile-status-bar .stats-info')).toBeNull();
  });

  it('switching unsubmitted question to 背题模式 and back to 练题模式 preserves draft answers, re-enables answering, and restores card/mobile stats', async () => {
    practiceDataSpy.getQuestionDetail.and.callFake(async (id: string) => ({
      id,
      questionBankId: 'bank-1',
      questionType: 1, // MultiSelect
      content: `多选题-${id}`,
      analysis: `多选解析-${id}`,
      knowledgePoints: ['线性表'],
      options: [
        { id: `${id}-opt-1`, content: '选项A', right: true, sort: 0 },
        { id: `${id}-opt-2`, content: '选项B', right: true, sort: 1 },
        { id: `${id}-opt-3`, content: '选项C', right: false, sort: 2 },
      ],
    }));

    const fixture = TestBed.createComponent(TrainComponent);
    const component = fixture.componentInstance;

    component.config = { title: '数据结构', trainingSource: 1, positionKey: 'bank:bank-1:all' };
    component.questionIds = ['q-1', 'q-2'];
    component.trainingRecords = [
      {
        id: 't-1',
        questionId: 'q-1',
        questionBankId: 'bank-1',
        trainingSource: 1,
        right: false,
        updatedAt: '2026-07-01T10:00:00Z',
      },
    ];

    component.ngOnChanges({
      trainingRecords: new SimpleChange([], component.trainingRecords, true),
      questionIds: new SimpleChange([], component.questionIds, true),
    });

    await fixture.whenStable();
    fixture.detectChanges();

    // Select q-2 and stage a draft multi-choice answer without submitting
    await component.onQuestionNumberSelected('q-2');
    component.onAnswerChanged('q-2-opt-1');
    fixture.detectChanges();

    const host = fixture.nativeElement as HTMLElement;
    const getBtn = (label: string) =>
      Array.from(host.querySelectorAll('.card-header button')).find(btn =>
        btn.textContent?.includes(label),
      ) as HTMLButtonElement;

    // Switch to 背题模式
    getBtn('背题').click();
    fixture.detectChanges();
    expect(host.textContent).toContain('多选解析-q-2');
    expect(component.isOptionDisabled()).toBeTrue();

    // Switch back to 练题模式
    getBtn('练题').click();
    fixture.detectChanges();

    expect(component.selectedQuestionId).toBe('q-2');
    expect(component.isOptionDisabled()).toBeFalse();
    expect(host.textContent).not.toContain('多选解析-q-2');
    expect(Array.from(component.selectedMultipleChoiceAnswerIds())).toEqual(['q-2-opt-1']);
    expect(component.getIncorrectQuestionIds().size).toBe(1);
    expect(host.querySelector('.mobile-status-bar .stats-info')).not.toBeNull();
  });

  it('keeps submitted result and analysis when switching between 练题模式 and 背题模式 on an in-session submitted question', async () => {
    practiceDataSpy.saveTrainingAnswer.and.resolveTo({ id: 't-new' } as any);

    const fixture = TestBed.createComponent(TrainComponent);
    const component = fixture.componentInstance;

    component.config = { title: '数据结构', trainingSource: 1, positionKey: 'bank:bank-1:all' };
    component.questionIds = ['q-1'];
    component.trainingRecords = [];

    component.ngOnChanges({
      trainingRecords: new SimpleChange([], component.trainingRecords, true),
      questionIds: new SimpleChange([], component.questionIds, true),
    });

    await fixture.whenStable();
    fixture.detectChanges();

    // Submit q-1 in 练题模式
    component.onSubmitted({ answers: new Set(['q-1-opt-1']), isCorrect: true });
    fixture.detectChanges();

    const host = fixture.nativeElement as HTMLElement;
    const getBtn = (label: string) =>
      Array.from(host.querySelectorAll('.card-header button')).find(btn =>
        btn.textContent?.includes(label),
      ) as HTMLButtonElement;

    getBtn('背题').click();
    fixture.detectChanges();
    expect(host.textContent).toContain('解析-q-1');
    expect(component.isOptionDisabled()).toBeTrue();

    getBtn('练题').click();
    fixture.detectChanges();
    expect(host.textContent).toContain('解析-q-1');
    expect(component.isOptionDisabled()).toBeTrue();
    expect(component.getCorrectQuestionIds().has('q-1')).toBeTrue();
  });
});
