"use client";

import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useState,
  useSyncExternalStore,
  type ReactNode,
} from "react";
import {
  clearLegacyTrainingDays,
  clearTrainingDays,
  readTrainingDays,
  writeTrainingDays,
} from "./onboarding-training-days-storage";
import type {
  DiaSemana,
  DiasEntrenamientoPorSemana,
  DuracionSesionMinutos,
  EntornoEntrenamiento,
  NivelExperiencia,
  ObjetivoEntrenamiento,
  OnboardingDraft,
  Sexo,
} from "../types/onboarding.types";

const trainingDaysListeners = new Set<() => void>();

function subscribeToStoredTrainingDays(listener: () => void) {
  trainingDaysListeners.add(listener);
  return () => {
    trainingDaysListeners.delete(listener);
  };
}

function getStoredTrainingDays(ownerId?: string): DiasEntrenamientoPorSemana | undefined {
  if (!ownerId || typeof window === "undefined") {
    return undefined;
  }

  try {
    return readTrainingDays(window.sessionStorage, ownerId);
  } catch {
    return undefined;
  }
}

type OnboardingContextValue = {
  draft: OnboardingDraft;
  clearStoredTrainingDays: () => void;
  setDiasEntrenamientoPorSemana: (
    diasEntrenamientoPorSemana: DiasEntrenamientoPorSemana,
  ) => void;
  setDiasPreferidos: (diasPreferidos: DiaSemana[] | undefined) => void;
  setDuracionSesionMinutos: (
    duracionSesionMinutos: DuracionSesionMinutos,
  ) => void;
  setEntornoEntrenamiento: (
    entornoEntrenamiento: EntornoEntrenamiento,
  ) => void;
  setEdad: (edad: number | undefined) => void;
  setEquipamientoIds: (equipamientoIds: string[] | undefined) => void;
  setNivelExperiencia: (nivelExperiencia: NivelExperiencia) => void;
  setObjetivo: (objetivo: ObjetivoEntrenamiento) => void;
  setPesoKg: (pesoKg: number | null | undefined) => void;
  setSexo: (sexo: Sexo) => void;
};

const OnboardingContext = createContext<OnboardingContextValue | null>(null);

export function OnboardingProvider({ children, ownerId }: { children: ReactNode; ownerId?: string }) {
  const [draft, setDraft] = useState<OnboardingDraft>({});
  useEffect(() => {
    try {
      clearLegacyTrainingDays(window.sessionStorage);
    } catch {
      // Browser storage is optional.
    }
  }, []);

  const storedTrainingDays = useSyncExternalStore(
    subscribeToStoredTrainingDays,
    () => getStoredTrainingDays(ownerId),
    () => undefined,
  );
  const resolvedDraft =
    draft.diasEntrenamientoPorSemana === undefined &&
    storedTrainingDays !== undefined
      ? {
          ...draft,
          diasEntrenamientoPorSemana: storedTrainingDays,
        }
      : draft;

  const setDiasEntrenamientoPorSemana = (
    diasEntrenamientoPorSemana: DiasEntrenamientoPorSemana,
  ) => {
    if (ownerId) {
      try {
        writeTrainingDays(window.sessionStorage, ownerId, diasEntrenamientoPorSemana);
      } catch {
        // The in-memory onboarding flow remains available if storage is blocked.
      }
      trainingDaysListeners.forEach((listener) => listener());
    }
    setDraft((currentDraft) => ({
      ...currentDraft,
      diasEntrenamientoPorSemana,
      diasPreferidos:
        currentDraft.diasPreferidos !== undefined &&
        currentDraft.diasPreferidos.length > diasEntrenamientoPorSemana
          ? undefined
          : currentDraft.diasPreferidos,
    }));
  };

  const setDiasPreferidos = (diasPreferidos: DiaSemana[] | undefined) => {
    setDraft((currentDraft) => ({ ...currentDraft, diasPreferidos }));
  };

  const setDuracionSesionMinutos = (
    duracionSesionMinutos: DuracionSesionMinutos,
  ) => {
    setDraft((currentDraft) => ({ ...currentDraft, duracionSesionMinutos }));
  };

  const setEntornoEntrenamiento = (
    entornoEntrenamiento: EntornoEntrenamiento,
  ) => {
    setDraft((currentDraft) => ({ ...currentDraft, entornoEntrenamiento }));
  };

  const setEdad = (edad: number | undefined) => {
    setDraft((currentDraft) => ({ ...currentDraft, edad }));
  };

  const setEquipamientoIds = useCallback(
    (equipamientoIds: string[] | undefined) => {
      setDraft((currentDraft) => ({ ...currentDraft, equipamientoIds }));
    },
    [],
  );

  const setNivelExperiencia = (nivelExperiencia: NivelExperiencia) => {
    setDraft((currentDraft) => ({ ...currentDraft, nivelExperiencia }));
  };

  const setObjetivo = (objetivo: ObjetivoEntrenamiento) => {
    setDraft((currentDraft) => ({ ...currentDraft, objetivo }));
  };

  const setPesoKg = (pesoKg: number | null | undefined) => {
    setDraft((currentDraft) => ({ ...currentDraft, pesoKg }));
  };

  const setSexo = (sexo: Sexo) => {
    setDraft((currentDraft) => ({ ...currentDraft, sexo }));
  };

  return (
    <OnboardingContext
      value={{
        draft: resolvedDraft,
        clearStoredTrainingDays: () => {
          if (!ownerId) return;
          try {
            clearTrainingDays(window.sessionStorage, ownerId);
          } catch {
            // Browser storage is optional.
          }
        },
        setDiasEntrenamientoPorSemana,
        setDiasPreferidos,
        setDuracionSesionMinutos,
        setEntornoEntrenamiento,
        setEdad,
        setEquipamientoIds,
        setNivelExperiencia,
        setObjetivo,
        setPesoKg,
        setSexo,
      }}
    >
      {children}
    </OnboardingContext>
  );
}

export function useOnboarding(): OnboardingContextValue {
  const context = useContext(OnboardingContext);

  if (!context) {
    throw new Error("useOnboarding debe utilizarse dentro de OnboardingProvider.");
  }

  return context;
}
