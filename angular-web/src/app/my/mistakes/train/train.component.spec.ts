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

  it('defaults to 练题模式 when mode queryParam is absent and respects mode=1', async () => {
    const first = setup({});
    await first.component.ngOnInit();
    expect(first.component.trainConfig.mode).toBe(0);

    const second = setup({ mode: '1' });
    await second.component.ngOnInit();
    expect(second.component.trainConfig.mode).toBe(1);
  });

  it('syncs URL mode queryParam with replaceUrl when user switches mode in <app-train>', async () => {
    const { fixture, component } = setup({});
    const activatedRoute = TestBed.inject(ActivatedRoute);

    await component.ngOnInit();
    await fixture.whenStable();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    practiceDataSpy.getMistakesList.calls.reset();
    practiceDataSpy.getTrainings.calls.reset();

    const host = fixture.nativeElement as HTMLElement;
    const memorizeBtn = Array.from(host.querySelectorAll('.card-header button')).find(btn =>
      btn.textContent?.includes('背题'),
    ) as HTMLButtonElement | undefined;
    expect(memorizeBtn).toBeTruthy();

    memorizeBtn!.click();
    fixture.detectChanges();

    expect(routerSpy.navigate).toHaveBeenCalledWith([], {
      relativeTo: activatedRoute,
      queryParams: { mode: 1 },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
    expect(component.trainConfig.mode).toBe(1);
    expect(practiceDataSpy.getMistakesList).not.toHaveBeenCalled();
    expect(practiceDataSpy.getTrainings).not.toHaveBeenCalled();
  });
});
