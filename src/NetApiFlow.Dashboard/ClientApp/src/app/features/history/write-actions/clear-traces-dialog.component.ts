import { Component, inject } from '@angular/core';
import { MatDialogModule } from '@angular/material/dialog';
import { ApiService } from '../../../core/api.service';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { WriteDialog } from './write-dialog';

@Component({
  selector: 'app-clear-traces-dialog',
  templateUrl: './clear-traces-dialog.component.html',
  styleUrl: './write-dialog.scss',
  imports: [MatDialogModule, TranslatePipe],
})
export class ClearTracesDialogComponent extends WriteDialog<true> {
  private readonly api = inject(ApiService);

  confirm(): void {
    this.send(this.api.deleteTraces(), () => true);
  }
}
