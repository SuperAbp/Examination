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
    ]);
    practiceDataSpy.getQuestionDetail.and.callFake(async (id: string) => ({
      id,
      questionBankId: 'bank-1',
      questionType: 0,
      content: `题干-${id}`,
      knowledgePoints: ['线性表', '链表'],
      options: [],
    }));
    practiceDataSpy.isFavorite.and.resolveTo(false);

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

  it('resumes at the most recently trained question within current questionIds and renders knowledge point badges', async () => {
    const fixture = TestBed.createComponent(TrainComponent);
    const component = fixture.componentInstance;

    component.config = { title: '数据结构 · 链表', mode: 0, trainingSource: 1 };
    // Current subset only has q-1, q-2, q-3; q-other was trained MORE recently in another KP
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
        // 500ms later than q-1 ('.' < 'Z' lexicographically, verifies epoch ms comparison)
        updatedAt: '2026-07-01T10:00:00.5Z',
      },
      {
        id: 't-other',
        questionId: 'q-other',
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

    // Must resume at q-2 (most recent INSIDE current questionIds), NOT fall back to q-1
    expect(component.selectedQuestionId).toBe('q-2');
    // Stats should only count questions within the active subset (q-other excluded)
    expect(component.getCorrectQuestionIds().size).toBe(1);
    expect(component.getIncorrectQuestionIds().size).toBe(1);

    // Must render knowledgePoints badges
    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('线性表');
    expect(text).toContain('链表');
  });

  it('starts from first question in memorize mode (mode=1) regardless of training history', async () => {
    const fixture = TestBed.createComponent(TrainComponent);
    const component = fixture.componentInstance;

    component.config = { title: '数据结构 · 链表', mode: 1, trainingSource: 1 };
    component.questionIds = ['q-1', 'q-2'];
    component.trainingRecords = [
      {
        id: 't-2',
        questionId: 'q-2',
        questionBankId: 'bank-1',
        trainingSource: 1,
        right: true,
        updatedAt: '2026-01-02T10:00:00.000Z',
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
});
