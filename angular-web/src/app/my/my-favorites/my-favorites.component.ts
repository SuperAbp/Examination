import { Component } from '@angular/core';
import { PracticeCollectionComponent } from '../../shared/components/practice-collection/practice-collection.component';

@Component({
  selector: 'app-my-favorites',
  templateUrl: './my-favorites.component.html',
  styleUrls: ['./my-favorites.component.scss'],
  imports: [PracticeCollectionComponent],
})
export class MyFavoritesComponent {}
