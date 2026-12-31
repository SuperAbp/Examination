import { Component } from '@angular/core';
import { PracticeCollectionComponent } from '../../shared/components/practice-collection/practice-collection.component';

@Component({
  selector: 'app-mistakes',
  templateUrl: './mistakes.component.html',
  styleUrls: ['./mistakes.component.scss'],
  imports: [PracticeCollectionComponent],
})
export class MistakesComponent {}
