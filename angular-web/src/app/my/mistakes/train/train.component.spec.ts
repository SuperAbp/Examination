import { LocalizationService } from '@abp/ng.core';
import { ToasterService } from '@abp/ng.theme.shared';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router } from '@angular/router';
import { NgbOffcanvas } from '@ng-bootstrap/ng-bootstrap';
import { of } from 'rxjs';
import { PracticeDataService } from '../../../offline/practice-data.service';
import { MistakesTrainComponent } from './train.component';

describe('MistakesTrainComponent', () => {
  let practiceDataSpy: jasmine.SpyObj<PracticeDataService>;
  let routerSpy: jasmine.SpyObj<Router>;

  function setup(queryParams: Record<string, string>) {
    TestBed.resetTestingModule();
    practiceDataSpy = jasmine.createSpyObj<PracticeDataService>('PracticeDataService', [
      'getMistakesList',
      'getTrainings',
      'getQuestionDetail',
      'isFavorite',
      'getTrainingPosition',
      'saveTrainingPosition',
    ]);
    routerSpy = jasmine.createSpyObj<Router>('Router', ['navigate']);

    const localizationStub = {
      instant: (key: string) => key,
      get: (key: string) => of(key),
      currentLang: 'zh-Hans',
      languageChange$: of('zh-Hans'),
    };

    practiceDataSpy.getMistakesList.and.resolveTo({
      items: [{ questionId: 'q-1' } as any],
      totalCount: 1,
    });
    practiceDataSpy.getTrainings.and.resolveTo({ items: [] });
    practiceDataSpy.getQuestionDetail.and.resolveTo({
      id: 'q-1',
      questionBankId: 'bank-1',
      questionType: 0,
      content: '错题1',
      analysis: '解析1',
      knowledgePoints: [],
      options: [],
    });
    practiceDataSpy.isFavorite.and.resolveTo(false);
    practiceDataSpy.getTrainingPosition.and.resolveTo(null);
    practiceDataSpy.saveTrainingPosition.and.resolveTo();

    TestBed.configureTestingModule({
      imports: [MistakesTrainComponent],
      providers: [
        { provide: PracticeDataService, useValue: practiceDataSpy },
        { provide: Router, useValue: routerSpy },
        { provide: ToasterService, useValue: jasmine.createSpyObj('ToasterService', ['warn']) },
        { provide: NgbOffcanvas, useValue: jasmine.createSpyObj('NgbOffcanvas', ['open']) },
        { provide: LocalizationService, useValue: localizationStub },
        {
          provide: ActivatedRoute,
          useValue: { queryParams: of(queryParams) },
        },
      ],
    });

    const fixture = TestBed.createComponent(MistakesTrainComponent);
    return { fixture, component: fixture.componentInstance };
  }

  it('sets mistake:all positionKey only for full mistakes list and omits it for single question or filtered lists', async () => {
    const full = setup({});
    await full.component.ngOnInit();
    expect(full.component.trainConfig.positionKey).toBe('mistake:all');

    const single = setup({ questionId: 'q-1' });
    await single.component.ngOnInit();
    expect(single.component.trainConfig.positionKey).toBeUndefined();

    const byType = setup({ type: '0' });
    await byType.component.ngOnInit();
    expect(byType.component.trainConfig.positionKey).toBeUndefined();

    const byContent = setup({ questionContent: '链表' });
    await byContent.component.ngOnInit();
    expect(byContent.component.trainConfig.positionKey).toBeUndefined();
  });

  it('ignores URL mode queryParam and does not write mode back to URL when switching mode in <app-train>', async () => {
    const { fixture, component } = setup({ mode: '1' });

    await component.ngOnInit();
    await fixture.whenStable();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    practiceDataSpy.getMistakesList.calls.reset();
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
    expect(practiceDataSpy.getMistakesList).not.toHaveBeenCalled();
    expect(practiceDataSpy.getTrainings).not.toHaveBeenCalled();
  });

  it('renders empty state when mistakes list is empty', async () => {
    const { fixture, component } = setup({});
    practiceDataSpy.getMistakesList.and.resolveTo({ items: [], totalCount: 0 });

    await component.ngOnInit();
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('暂无题目');
  });
});
