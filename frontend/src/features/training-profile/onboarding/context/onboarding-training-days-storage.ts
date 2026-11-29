import {
  diasEntrenamientoPorSemanaValues,
  type DiasEntrenamientoPorSemana,
} from "../types/onboarding.types";

const prefix = "entrenate:onboarding:training-days";

export function readTrainingDays(storage: Storage, ownerId: string): DiasEntrenamientoPorSemana | undefined {
  const value = Number(storage.getItem(`${prefix}:${ownerId}`));
  return diasEntrenamientoPorSemanaValues.find((days) => days === value);
}

export function writeTrainingDays(storage: Storage, ownerId: string, days: DiasEntrenamientoPorSemana): void {
  storage.setItem(`${prefix}:${ownerId}`, String(days));
}

export function clearTrainingDays(storage: Storage, ownerId: string): void {
  storage.removeItem(`${prefix}:${ownerId}`);
}

export function clearLegacyTrainingDays(storage: Storage): void {
  storage.removeItem(prefix);
}
