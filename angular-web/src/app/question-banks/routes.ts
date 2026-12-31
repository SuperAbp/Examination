import { Routes } from '@angular/router';
import { MistakesComponent } from '../my/mistakes/mistakes.component';
import { MyFavoritesComponent } from '../my/my-favorites/my-favorites.component';
import { QuestionBanksComponent } from './question-banks.component';
import { QuestionBanksDetailComponent } from './detail/detail.component';
import { QuestionBanksTrainComponent } from './train/train.component';

export const routes: Routes = [
  {
    path: 'question-banks',
    component: QuestionBanksComponent,
  },
  {
    path: 'question-banks/:id',
    component: QuestionBanksDetailComponent,
  },
  {
    path: 'question-banks/:id/train',
    component: QuestionBanksTrainComponent,
  },
  {
    path: 'question-banks/:id/favorites',
    component: MyFavoritesComponent,
  },
  {
    path: 'question-banks/:id/mistakes',
    component: MistakesComponent,
  },
];
