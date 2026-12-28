import { RestService, Rest } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import type { UserOfflinePracticePackageDto } from '../offline-practice/models';

@Injectable({
  providedIn: 'root',
})
export class OfflinePracticeService {
  private restService = inject(RestService);
  apiName = 'Default';

  getUserPracticePackage = (config?: Partial<Rest.Config>) =>
    this.restService.request<any, UserOfflinePracticePackageDto>(
      {
        method: 'GET',
        url: '/api/offline/user-practice-package',
      },
      { apiName: this.apiName, ...config },
    );
}
