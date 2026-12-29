import { HttpErrorResponse } from '@angular/common/http';
import { TranslationKey } from '../../../core/i18n/translations';

export interface WriteFailure {
  messageKey: TranslationKey;
  detail: string;
  mayHaveHappened: boolean;
}

const STORAGE_SCHEMA_MISSING_PROBLEM = 'urn:netapiflow:problem:storage-schema-missing';

export function describeWriteFailure(error: HttpErrorResponse): WriteFailure {
  if (error.status === 403) {
    return {
      messageKey: 'history.write.refused',
      detail: error.error?.detail ?? '',
      mayHaveHappened: false,
    };
  }
  if (error.status === 503 && error.error?.type === STORAGE_SCHEMA_MISSING_PROBLEM) {
    return { messageKey: 'storage.schemaMissing', detail: '', mayHaveHappened: false };
  }
  return { messageKey: 'history.write.unconfirmed', detail: '', mayHaveHappened: true };
}
