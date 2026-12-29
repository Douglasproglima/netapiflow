import { Injectable, computed, signal } from '@angular/core';
import { SupportedLanguage, TRANSLATIONS, TranslationKey } from './translations';

export const LANGUAGE_STORAGE_KEY = 'naf-lang';
const DEFAULT_LANGUAGE: SupportedLanguage = 'pt-BR';

export function interpolate(template: string, values: Record<string, string | number>): string {
  return Object.keys(values).reduce(
    (text, placeholder) => text.replaceAll(`{${placeholder}}`, String(values[placeholder])),
    template,
  );
}

function readStoredLanguage(): SupportedLanguage {
  try {
    const stored = localStorage.getItem(LANGUAGE_STORAGE_KEY);
    return stored === 'pt-BR' || stored === 'en' ? stored : DEFAULT_LANGUAGE;
  } catch {
    return DEFAULT_LANGUAGE;
  }
}

function rememberLanguageWhereStorageAllows(language: SupportedLanguage): boolean {
  try {
    localStorage.setItem(LANGUAGE_STORAGE_KEY, language);
    return true;
  } catch {
    return false;
  }
}

@Injectable({ providedIn: 'root' })
export class LanguageService {
  readonly language = signal<SupportedLanguage>(readStoredLanguage());

  readonly dictionary = computed(() => TRANSLATIONS[this.language()]);

  setLanguage(language: SupportedLanguage): void {
    this.language.set(language);
    rememberLanguageWhereStorageAllows(language);
  }

  translate(key: TranslationKey, values?: Record<string, string | number>): string {
    const template = this.dictionary()[key];
    return values ? interpolate(template, values) : template;
  }
}
