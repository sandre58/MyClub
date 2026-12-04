import type { TFunction } from 'i18next';

/** Lightweight stub used in unit tests. */
export type DynamicTranslateStub = (
  key: string,
  options?: Record<string, unknown>,
) => string;

/** `useTranslation(ns).t` and test stubs for helpers with runtime string keys. */
export type DynamicTranslate =
  TFunction<string, undefined> | DynamicTranslateStub;
