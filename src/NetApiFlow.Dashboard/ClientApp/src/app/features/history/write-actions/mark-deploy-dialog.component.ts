import { Component, inject, signal } from '@angular/core';
import { MatDialogModule } from '@angular/material/dialog';
import { ApiService } from '../../../core/api.service';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { DeployAnnotation } from '../../../core/models';
import { WriteDialog } from './write-dialog';

@Component({
  selector: 'app-mark-deploy-dialog',
  templateUrl: './mark-deploy-dialog.component.html',
  styleUrl: './write-dialog.scss',
  imports: [MatDialogModule, TranslatePipe],
})
export class MarkDeployDialogComponent extends WriteDialog<DeployAnnotation> {
  private readonly api = inject(ApiService);

  readonly label = signal('');

  onLabelInput(event: Event): void {
    this.label.set((event.target as HTMLInputElement).value);
  }

  submit(event: Event): void {
    event.preventDefault();
    const label = this.label().trim();
    if (label) {
      this.send(this.api.createDeploy(label), (deploy) => deploy as DeployAnnotation);
    }
  }
}
