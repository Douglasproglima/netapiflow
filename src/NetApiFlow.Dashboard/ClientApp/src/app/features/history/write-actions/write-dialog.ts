import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, Directive, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { Observable } from 'rxjs';
import { describeWriteFailure, WriteFailure } from './write-failure';

export interface WriteDialogData {
  onUnconfirmed: () => void;
}

@Directive()
export abstract class WriteDialog<TResult> {
  private readonly dialogRef = inject<MatDialogRef<unknown, TResult>>(MatDialogRef);
  private readonly data = inject<WriteDialogData>(MAT_DIALOG_DATA);
  private readonly destroyRef = inject(DestroyRef);

  readonly sending = signal(false);
  readonly failure = signal<WriteFailure | null>(null);

  protected send(request: Observable<unknown>, toResult: (response: unknown) => TResult): void {
    if (this.sending()) {
      return;
    }
    this.sending.set(true);
    this.failure.set(null);
    this.dialogRef.disableClose = true;
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (response) => this.dialogRef.close(toResult(response)),
      error: (error: HttpErrorResponse) => this.fail(error),
    });
  }

  private fail(error: HttpErrorResponse): void {
    if (error.status === 401) {
      this.dialogRef.close();
      return;
    }
    const failure = describeWriteFailure(error);
    this.failure.set(failure);
    this.sending.set(false);
    this.dialogRef.disableClose = false;
    if (failure.mayHaveHappened) {
      this.data.onUnconfirmed();
    }
  }
}
