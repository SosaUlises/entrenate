"use client";

import {
  ArrowLeft,
  ChevronDown,
  RefreshCw,
  SlidersHorizontal,
} from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Chip } from "@/components/ui/chip";
import { CoachEyes } from "@/components/ui/coach-eyes";
import { Input } from "@/components/ui/input";
import { SegmentedControl } from "@/components/ui/segmented-control";
import { Skeleton } from "@/components/ui/skeleton";
import { Spinner } from "@/components/ui/spinner";
import { useTrainingProfileGate } from "@/features/training-profile/gate/training-profile-gate";
import {
  generateSessionAdaptationProposalAction,
} from "../actions/generate-session-adaptation-proposal.action";
import {
  getAdaptiveTrainingSetupAction,
  type AdaptiveTrainingSetupData,
  type GetAdaptiveTrainingSetupActionResult,
} from "../actions/get-adaptive-training-setup.action";
import type {
  SessionAdaptationProposalResponse,
  SessionAdaptationRequest,
  SessionEffortPreference,
} from "../types/adaptive-training.types";
import { AdaptiveTrainingProposalReview } from "./adaptive-training-proposal-review";

const TIME_PRESETS = [30, 40, 45, 60, 90] as const;

type SetupState =
  | { status: "error" }
  | { status: "loading" }
  | { status: "not-found" }
  | { data: AdaptiveTrainingSetupData; status: "ready" };

type ProposalState =
  | { status: "idle" }
  | { request: SessionAdaptationRequest; status: "loading" }
  | {
      proposal: SessionAdaptationProposalResponse;
      request: SessionAdaptationRequest;
      status: "ready";
    }
  | {
      request: SessionAdaptationRequest;
      status: "error" | "validation-error";
    };

type TimeMode = "none" | "preset" | "custom";
type EquipmentMode = "habitual" | "custom" | "none";

function useCompactViewportHeight(): boolean {
  const [isCompact, setIsCompact] = useState(false);

  useEffect(() => {
    if (typeof window === "undefined" || !window.matchMedia) return;
    const media = window.matchMedia("(max-height: 700px)");
    const sync = () => setIsCompact(media.matches);
    sync();
    media.addEventListener("change", sync);
    return () => media.removeEventListener("change", sync);
  }, []);

  return isCompact;
}

export function AdaptiveTrainingSetup({
  routineDayId,
  routineId,
}: {
  routineDayId: string;
  routineId: string;
}) {
  const router = useRouter();
  const { invalidateSession, recordPresence } = useTrainingProfileGate();
  const [state, setState] = useState<SetupState>({ status: "loading" });
  const [requestKey, setRequestKey] = useState(0);

  const handleResult = useCallback(
    (result: GetAdaptiveTrainingSetupActionResult) => {
      if (result.status === "unauthenticated") {
        invalidateSession();
        router.replace("/login");
        return;
      }

      if (result.status === "missing-profile") {
        recordPresence("missing");
        router.replace("/onboarding");
        return;
      }

      setState(result);
    },
    [invalidateSession, recordPresence, router],
  );

  useEffect(() => {
    let active = true;

    void getAdaptiveTrainingSetupAction(routineId, routineDayId).then(
      (result) => {
        if (active) handleResult(result);
      },
      () => {
        if (active) setState({ status: "error" });
      },
    );

    return () => {
      active = false;
    };
  }, [handleResult, requestKey, routineDayId, routineId]);

  return (
    <section
      aria-busy={state.status === "loading"}
      aria-labelledby="adaptive-training-title"
      className="mx-auto w-full min-w-0 max-w-[37.5rem]"
    >
      <header className="flex items-center gap-2">
        <Link
          aria-label="Volver al detalle de la rutina"
          className="-ml-2 flex size-11 shrink-0 items-center justify-center rounded-control-sm text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-interactive hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none"
          href={`/routines/${encodeURIComponent(routineId)}`}
        >
          <ArrowLeft aria-hidden="true" size={20} strokeWidth={2} />
        </Link>
        <p className="min-w-0 truncate font-brand text-lg font-semibold leading-6 text-text-primary">
          Adaptar entrenamiento
        </p>
      </header>

      {state.status === "loading" ? (
        <AdaptiveTrainingSetupSkeleton />
      ) : state.status === "error" ? (
        <div className="mt-6 rounded-container border border-border bg-surface-elevated p-4 sm:p-5">
          <h1
            className="font-brand text-xl font-semibold text-text-primary"
            id="adaptive-training-title"
          >
            No pudimos cargar tu sesión
          </h1>
          <Alert className="mt-3" variant="error">
            Revisá tu conexión e intentá nuevamente.
          </Alert>
          <Button
            className="mt-4"
            fullWidth
            onClick={() => {
              setState({ status: "loading" });
              setRequestKey((key) => key + 1);
            }}
            size="lg"
            variant="secondary"
          >
            Reintentar
          </Button>
        </div>
      ) : state.status === "not-found" ? (
        <div className="mt-6 rounded-container border border-border bg-surface-elevated p-4 sm:p-5">
          <h1
            className="font-brand text-xl font-semibold text-text-primary"
            id="adaptive-training-title"
          >
            Día de rutina no encontrado
          </h1>
          <p className="mt-2 text-sm leading-6 text-text-secondary">
            No encontramos el día de rutina que querés adaptar.
          </p>
          <Link
            className="mt-4 inline-flex min-h-11 items-center text-sm font-semibold text-thermal-accent hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus"
            href={`/routines/${encodeURIComponent(routineId)}`}
          >
            Volver a la rutina
          </Link>
        </div>
      ) : !state.data.routine.activa ? (
        <div className="mt-6 rounded-container border border-border bg-surface-elevated p-4 sm:p-5">
          <h1
            className="font-brand text-xl font-semibold text-text-primary"
            id="adaptive-training-title"
          >
            Rutina no activa
          </h1>
          <Alert className="mt-3" variant="warning">
            Solo podés adaptar un día de tu rutina activa.
          </Alert>
          <Link
            className="mt-4 inline-flex min-h-11 items-center text-sm font-semibold text-thermal-accent hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus"
            href={`/routines/${encodeURIComponent(routineId)}`}
          >
            Volver a la rutina
          </Link>
        </div>
      ) : (
        <AdaptiveTrainingForm data={state.data} />
      )}
    </section>
  );
}

function AdaptiveTrainingForm({ data }: { data: AdaptiveTrainingSetupData }) {
  const router = useRouter();
  const { invalidateSession } = useTrainingProfileGate();
  const isCompactHeight = useCompactViewportHeight();
  const requestEpochRef = useRef(0);
  const requestInFlightRef = useRef(false);

  const activeEquipmentById = useMemo(
    () => new Map(data.equipment.map((item) => [item.id, item])),
    [data.equipment],
  );
  const habitualEquipment = useMemo(
    () =>
      data.profile.equipamientos.filter((item) => activeEquipmentById.has(item.id)),
    [activeEquipmentById, data.profile.equipamientos],
  );
  const habitualEquipmentIds = useMemo(
    () => habitualEquipment.map((item) => item.id),
    [habitualEquipment],
  );

  // Preserves exact backend contract default: null (no additional time/equipment restriction), Normal effort.
  const [timeMode, setTimeMode] = useState<TimeMode>("none");
  const [availableMinutes, setAvailableMinutes] = useState<number | null>(null);
  const [customMinutesInput, setCustomMinutesInput] = useState("");
  const [equipmentMode, setEquipmentMode] = useState<EquipmentMode>("habitual");
  const [customEquipmentIds, setCustomEquipmentIds] = useState<string[]>(
    () => habitualEquipmentIds,
  );
  const [excludedExerciseIds, setExcludedExerciseIds] = useState<string[]>([]);
  const [effortPreference, setEffortPreference] =
    useState<SessionEffortPreference>("Normal");
  const [proposalState, setProposalState] = useState<ProposalState>({
    status: "idle",
  });

  const availableEquipmentIds: string[] | null = useMemo(() => {
    if (equipmentMode === "habitual") return null;
    if (equipmentMode === "none") return [];
    return customEquipmentIds;
  }, [customEquipmentIds, equipmentMode]);

  useEffect(() => {
    const epochRef = requestEpochRef;
    return () => {
      epochRef.current += 1;
    };
  }, []);

  const dayExercises = useMemo(() => {
    const byId = new Map<string, (typeof data.day.ejercicios)[number]>();
    [...data.day.ejercicios]
      .sort((a, b) => a.orden - b.orden)
      .forEach((exercise) => {
        if (!byId.has(exercise.ejercicioId)) {
          byId.set(exercise.ejercicioId, exercise);
        }
      });
    return [...byId.values()];
  }, [data]);

  const totalOriginalSets = useMemo(
    () => data.day.ejercicios.reduce((sum, ex) => sum + ex.cantidadSeries, 0),
    [data.day.ejercicios],
  );

  const parsedCustomMinutes =
    timeMode === "custom"
      ? customMinutesInput.trim() === ""
        ? null
        : Number(customMinutesInput.trim())
      : availableMinutes;

  const effectiveMinutes =
    timeMode === "none" ? null : parsedCustomMinutes;

  const isCustomEmpty =
    timeMode === "custom" && customMinutesInput.trim() === "";
  const hasInvalidMinutes =
    effectiveMinutes !== null &&
    (!Number.isInteger(effectiveMinutes) ||
      effectiveMinutes < 15 ||
      effectiveMinutes > 240);

  const request: SessionAdaptationRequest = useMemo(
    () => ({
      availableEquipmentIds,
      availableMinutes: effectiveMinutes,
      effortPreference,
      excludedExerciseIds,
      routineDayId: data.day.id,
    }),
    [
      availableEquipmentIds,
      data.day.id,
      effectiveMinutes,
      effortPreference,
      excludedExerciseIds,
    ],
  );

  const generateProposal = async (sourceRequest: SessionAdaptationRequest) => {
    if (requestInFlightRef.current) return;

    const epoch = ++requestEpochRef.current;
    requestInFlightRef.current = true;
    setProposalState({ request: sourceRequest, status: "loading" });

    try {
      const result = await generateSessionAdaptationProposalAction(sourceRequest);
      if (epoch !== requestEpochRef.current) return;

      if (result.status === "unauthenticated") {
        invalidateSession();
        router.replace("/login");
        return;
      }

      if (result.status === "ready") {
        setProposalState({
          proposal: result.proposal,
          request: sourceRequest,
          status: "ready",
        });
        return;
      }

      setProposalState({ request: sourceRequest, status: result.status });
    } catch {
      if (epoch === requestEpochRef.current) {
        setProposalState({ request: sourceRequest, status: "error" });
      }
    } finally {
      if (epoch === requestEpochRef.current) {
        requestInFlightRef.current = false;
      }
    }
  };

  const toggleAvailableEquipment = (equipmentId: string) => {
    setCustomEquipmentIds((current) =>
      current.includes(equipmentId)
        ? current.filter((id) => id !== equipmentId)
        : [...current, equipmentId],
    );
  };

  const toggleExcludedExercise = (exerciseId: string) => {
    setExcludedExerciseIds((current) =>
      current.includes(exerciseId)
        ? current.filter((id) => id !== exerciseId)
        : [...current, exerciseId],
    );
  };

  if (proposalState.status === "loading") {
    return (
      <div
        aria-live="polite"
        className="mt-10 flex flex-col items-center px-2 py-8 text-center"
        role="status"
      >
        <CoachEyes
          ambientMotion={false}
          expression="concentration"
          operationalState="processing"
          size={96}
        />
        <h1
          className="mt-4 font-brand text-[1.75rem] font-semibold leading-[1.2] text-text-primary"
          id="adaptive-training-title"
        >
          Adaptando tu entrenamiento...
        </h1>
        <p className="mt-2 max-w-sm text-[0.9375rem] leading-6 text-text-secondary">
          Estoy revisando tu sesión y las condiciones de hoy.
        </p>
        <div className="mt-6 flex items-center gap-2.5 text-sm font-medium text-text-muted">
          <Spinner className="size-4 text-primary" label="Generando adaptación" />
          <span>Calculando propuesta</span>
        </div>
      </div>
    );
  }

  if (proposalState.status === "ready") {
    return (
      <AdaptiveTrainingProposalReview
        dayName={data.day.nombre}
        onEdit={() => setProposalState({ status: "idle" })}
        onInvalidate={() => setProposalState({ status: "idle" })}
        onRegenerate={() => generateProposal(proposalState.request)}
        proposal={proposalState.proposal}
        request={proposalState.request}
      />
    );
  }

  if (
    proposalState.status === "error" ||
    proposalState.status === "validation-error"
  ) {
    const isValidation = proposalState.status === "validation-error";

    return (
      <div className="mt-8 flex flex-col items-center text-center">
        <CoachEyes
          ambientMotion
          expression="concern"
          operationalState="available"
          size={76}
        />
        <h1
          className="mt-3 font-brand text-[1.75rem] font-semibold leading-[1.2] text-text-primary"
          id="adaptive-training-title"
        >
          {isValidation
            ? "Revisá las condiciones"
            : "No pudimos generar la adaptación"}
        </h1>
        <div className="mt-5 w-full rounded-container border border-border bg-surface-elevated p-4 text-left sm:p-5">
          <Alert variant="error">
            {isValidation
              ? "Alguna condición no es válida para preparar la sesión. Volvé y corregila."
              : "Conservamos las condiciones que elegiste. Podés reintentar sin configurarlas de nuevo."}
          </Alert>
          <div className="mt-4 flex flex-col gap-2 sm:flex-row">
            {!isValidation ? (
              <Button
                fullWidth
                onClick={() => void generateProposal(proposalState.request)}
                size="lg"
                variant="primary"
              >
                <RefreshCw aria-hidden="true" strokeWidth={2} />
                Reintentar
              </Button>
            ) : null}
            <Button
              fullWidth
              onClick={() => setProposalState({ status: "idle" })}
              size="lg"
              variant={isValidation ? "primary" : "secondary"}
            >
              Volver a condiciones
            </Button>
          </div>
        </div>
      </div>
    );
  }

  const equipmentSummary =
    equipmentMode === "habitual"
      ? "Equipamiento habitual del perfil"
      : equipmentMode === "none"
        ? "Sin equipamiento hoy"
        : customEquipmentIds.length === 0
          ? "Sin equipamiento seleccionado hoy"
          : `${customEquipmentIds.length} de ${habitualEquipment.length} disponibles hoy`;

  const excludedSummary =
    excludedExerciseIds.length === 0
      ? "Ninguno excluido"
      : `${excludedExerciseIds.length} ${excludedExerciseIds.length === 1 ? "ejercicio excluido" : "ejercicios excluidos"}`;

  const canPrepare = !hasInvalidMinutes && !isCustomEmpty;

  return (
    <div className="mt-4 space-y-6 pb-2 [@media(min-height:701px)]:mt-6">
      {/* Coach presence */}
      <div className="flex flex-col items-center text-center">
        <CoachEyes
          ambientMotion
          expression="attention"
          operationalState="available"
          size={isCompactHeight ? 112 : 128}
        />
        <h1
          className="mt-2 font-brand text-[2rem] font-bold leading-[1.16] tracking-[-0.015em] text-text-primary [@media(max-height:700px)]:text-[1.75rem]"
          id="adaptive-training-title"
        >
          ¿Qué cambia hoy?
        </h1>
        <p className="mt-2 max-w-md text-[0.9375rem] font-medium leading-6 text-text-secondary">
          Contame qué necesitás y adaptemos tu entrenamiento.
        </p>
      </div>

      {/* Original session compact summary */}
      <section
        aria-label="Sesión original"
        className="rounded-container border border-border bg-surface-elevated p-4 sm:p-5"
      >
        <p className="text-[0.8125rem] font-semibold leading-5 text-text-muted">
          Sesión original · {data.routine.nombre}
        </p>
        <p className="mt-1 break-words font-brand text-[1.25rem] font-semibold leading-7 text-text-primary">
          {data.day.nombre}
        </p>
        <p className="mt-1.5 text-sm font-medium leading-5 text-text-secondary tabular-data">
          {data.day.ejercicios.length}{" "}
          {data.day.ejercicios.length === 1 ? "ejercicio" : "ejercicios"} ·{" "}
          {totalOriginalSets} {totalOriginalSets === 1 ? "serie" : "series"}
        </p>
      </section>

      {/* Time available */}
      <fieldset className="space-y-3">
        <legend className="font-brand text-[1.125rem] font-semibold leading-6 text-text-primary">
          ¿Cuánto tiempo tenés?
        </legend>
        <p className="text-sm leading-5 text-text-secondary">
          Indicá el máximo disponible hoy o dejalo sin límite adicional.
        </p>

        <div className="flex flex-wrap gap-2">
          <Chip
            onClick={() => {
              setTimeMode("none");
              setAvailableMinutes(null);
            }}
            selected={timeMode === "none"}
            variant="filter"
          >
            Sin límite adicional
          </Chip>

          {TIME_PRESETS.map((minutes) => (
            <Chip
              key={minutes}
              onClick={() => {
                setTimeMode("preset");
                setAvailableMinutes(minutes);
              }}
              selected={timeMode === "preset" && availableMinutes === minutes}
              variant="filter"
            >
              {minutes} min
            </Chip>
          ))}

          <Chip
            onClick={() => {
              setTimeMode("custom");
              if (availableMinutes !== null && customMinutesInput === "") {
                setCustomMinutesInput(String(availableMinutes));
              }
            }}
            selected={timeMode === "custom"}
            variant="filter"
          >
            Otro
          </Chip>
        </div>

        {timeMode === "custom" ? (
          <div className="pt-1">
            <label className="relative block">
              <span className="sr-only">Minutos disponibles hoy (entre 15 y 240)</span>
              <Input
                aria-describedby="adaptive-custom-minutes-help"
                aria-invalid={hasInvalidMinutes}
                className="pr-14 font-brand font-semibold tabular-data"
                hasError={hasInvalidMinutes}
                inputMode="numeric"
                max={240}
                min={15}
                onChange={(event) => setCustomMinutesInput(event.target.value)}
                placeholder="Ej. 50"
                step={1}
                type="number"
                value={customMinutesInput}
              />
              <span className="pointer-events-none absolute top-1/2 right-4 -translate-y-1/2 text-[0.8125rem] font-semibold text-text-muted">
                min
              </span>
            </label>
            <p
              className={`mt-1.5 text-[0.8125rem] leading-5 ${hasInvalidMinutes ? "text-error" : "text-text-muted"}`}
              id="adaptive-custom-minutes-help"
              role={hasInvalidMinutes ? "alert" : undefined}
            >
              {hasInvalidMinutes
                ? "Ingresá un número entero entre 15 y 240 minutos."
                : "Ingresá un valor entre 15 y 240 minutos."}
            </p>
          </div>
        ) : null}
      </fieldset>

      {/* Effort preference */}
      <fieldset className="space-y-3">
        <legend className="font-brand text-[1.125rem] font-semibold leading-6 text-text-primary">
          ¿Cómo querés entrenar?
        </legend>
        <SegmentedControl<SessionEffortPreference>
          ariaLabel="Preferencia de esfuerzo para hoy"
          fullWidth
          onChange={setEffortPreference}
          options={[
            { label: "Normal", value: "Normal" },
            { label: "Más liviano", value: "Lighter" },
          ]}
          value={effortPreference}
        />
        <p className="text-[0.8125rem] leading-5 text-text-muted">
          {effortPreference === "Lighter"
            ? "Ajusta el RIR objetivo y reduce volumen accesorio cuando corresponde, sin alterar tu rutina base."
            : "Mantiene la exigencia habitual de tu rutina para hoy."}
        </p>
      </fieldset>

      {/* Expandable additional conditions */}
      <div className="space-y-2.5">
        <details className="group rounded-card border border-border bg-surface-elevated">
          <summary className="flex min-h-14 cursor-pointer list-none items-center justify-between gap-3 rounded-card px-4 py-3.5 transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-interactive/60 focus-visible:outline-2 focus-visible:outline-offset-[-2px] focus-visible:outline-focus motion-reduce:transition-none [&::-webkit-details-marker]:hidden">
            <span className="min-w-0">
              <span className="block font-brand text-[1.0625rem] font-semibold leading-6 text-text-primary">
                Equipamiento disponible
              </span>
              <span className="block text-[0.8125rem] leading-5 text-text-muted">
                {equipmentSummary}
              </span>
            </span>
            <ChevronDown
              aria-hidden="true"
              className="shrink-0 text-text-muted transition-transform duration-[var(--motion-standard)] ease-[var(--ease-precise)] group-open:rotate-180 motion-reduce:transition-none"
              size={18}
            />
          </summary>

          <div className="space-y-3 border-t border-border/70 px-4 py-4">
            <p className="text-[0.8125rem] leading-5 text-text-secondary">
              Elegí cómo querés configurar el equipamiento para hoy. Esto no cambia tu perfil guardado.
            </p>
            <div className="flex flex-wrap gap-2">
              <Chip
                onClick={() => setEquipmentMode("habitual")}
                selected={equipmentMode === "habitual"}
                variant="filter"
              >
                Usar equipamiento habitual
              </Chip>
              <Chip
                onClick={() => setEquipmentMode("custom")}
                selected={equipmentMode === "custom"}
                variant="filter"
              >
                Personalizar disponibilidad
              </Chip>
              <Chip
                onClick={() => setEquipmentMode("none")}
                selected={equipmentMode === "none"}
                variant="filter"
              >
                Sin equipamiento
              </Chip>
            </div>

            {equipmentMode === "custom" ? (
              habitualEquipment.length > 0 ? (
                <div className="space-y-3 border-t border-border/60 pt-3">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <span className="text-[0.8125rem] font-medium text-text-muted tabular-data">
                      {customEquipmentIds.length} de {habitualEquipment.length} seleccionados
                    </span>
                    <div className="flex items-center gap-3">
                      <button
                        className="min-h-11 px-1 text-[0.8125rem] font-semibold text-text-secondary hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus disabled:opacity-45"
                        disabled={customEquipmentIds.length === habitualEquipment.length}
                        onClick={() => setCustomEquipmentIds(habitualEquipmentIds)}
                        type="button"
                      >
                        Seleccionar todos
                      </button>
                      <button
                        className="min-h-11 px-1 text-[0.8125rem] font-semibold text-text-secondary hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus disabled:opacity-45"
                        disabled={customEquipmentIds.length === 0}
                        onClick={() => setCustomEquipmentIds([])}
                        type="button"
                      >
                        Deseleccionar todos
                      </button>
                    </div>
                  </div>

                  <div className="flex flex-wrap gap-2">
                    {habitualEquipment.map((item) => (
                      <Chip
                        key={item.id}
                        onClick={() => toggleAvailableEquipment(item.id)}
                        selected={customEquipmentIds.includes(item.id)}
                        variant="filter"
                      >
                        {item.nombre}
                      </Chip>
                    ))}
                  </div>

                  {customEquipmentIds.length === 0 ? (
                    <p className="text-[0.8125rem] leading-5 text-warning">
                      Sin elementos seleccionados: equivale a entrenar sin equipamiento hoy.
                    </p>
                  ) : null}
                </div>
              ) : (
                <p className="border-t border-border/60 pt-3 text-[0.8125rem] leading-5 text-text-muted">
                  No tenés equipamiento adicional declarado en tu perfil.
                </p>
              )
            ) : null}
          </div>
        </details>

        <details className="group rounded-card border border-border bg-surface-elevated">
          <summary className="flex min-h-14 cursor-pointer list-none items-center justify-between gap-3 rounded-card px-4 py-3.5 transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-interactive/60 focus-visible:outline-2 focus-visible:outline-offset-[-2px] focus-visible:outline-focus motion-reduce:transition-none [&::-webkit-details-marker]:hidden">
            <span className="min-w-0">
              <span className="block font-brand text-[1.0625rem] font-semibold leading-6 text-text-primary">
                Ejercicios que prefiero evitar
              </span>
              <span className="block text-[0.8125rem] leading-5 text-text-muted">
                {excludedSummary}
              </span>
            </span>
            <ChevronDown
              aria-hidden="true"
              className="shrink-0 text-text-muted transition-transform duration-[var(--motion-standard)] ease-[var(--ease-precise)] group-open:rotate-180 motion-reduce:transition-none"
              size={18}
            />
          </summary>

          <div className="space-y-3 border-t border-border/70 px-4 py-4">
            <p className="text-[0.8125rem] leading-5 text-text-secondary">
              Marcá los ejercicios que preferís evitar solo en la sesión de hoy.
            </p>
            {dayExercises.length > 0 ? (
              <div className="flex flex-wrap gap-2">
                {dayExercises.map((exercise) => {
                  const isExcluded = excludedExerciseIds.includes(
                    exercise.ejercicioId,
                  );
                  return (
                    <Chip
                      key={exercise.ejercicioId}
                      onClick={() => toggleExcludedExercise(exercise.ejercicioId)}
                      selected={isExcluded}
                      variant="filter"
                    >
                      {exercise.nombre}
                    </Chip>
                  );
                })}
              </div>
            ) : (
              <p className="text-[0.8125rem] leading-5 text-text-muted">
                Este día no tiene ejercicios cargados.
              </p>
            )}
          </div>
        </details>
      </div>

      {/* Primary CTA */}
      <div className="flex flex-col items-center gap-2.5 pt-2">
        <Button
          disabled={!canPrepare}
          fullWidth
          onClick={() => void generateProposal(request)}
          size="lg"
          variant="primary"
        >
          <SlidersHorizontal aria-hidden="true" strokeWidth={2} />
          Preparar adaptación
        </Button>
        <p className="text-center text-[0.8125rem] leading-5 text-text-muted">
          Tu rutina original no se modificará.
        </p>
      </div>
    </div>
  );
}

function AdaptiveTrainingSetupSkeleton() {
  return (
    <div
      aria-label="Cargando configuración de adaptación"
      className="mt-6 space-y-5"
      role="status"
    >
      <div className="flex flex-col items-center gap-3 py-4">
        <Skeleton className="h-16 w-32" rounded="full" />
        <Skeleton className="h-7 w-48" rounded="sm" />
        <Skeleton className="h-4 w-64" rounded="sm" />
      </div>
      <div className="rounded-container border border-border bg-surface-elevated p-4 sm:p-5">
        <Skeleton className="h-4 w-36" rounded="sm" />
        <Skeleton className="mt-2 h-6 w-48" rounded="sm" />
        <Skeleton className="mt-2 h-4 w-32" rounded="sm" />
      </div>
      <Skeleton className="h-14 w-full" rounded="md" />
    </div>
  );
}
