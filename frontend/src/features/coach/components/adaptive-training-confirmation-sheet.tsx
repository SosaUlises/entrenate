"use client";

import { Play, RefreshCw } from "lucide-react";
import { useRouter } from "next/navigation";
import { useRef, useState } from "react";
import { Alert } from "@/components/ui/alert";
import { BottomSheet } from "@/components/ui/bottom-sheet";
import { Button } from "@/components/ui/button";
import { useTrainingProfileGate } from "@/features/training-profile/gate/training-profile-gate";
import { ActiveSessionRecoveryDialog } from "@/features/training/components/active-session-recovery-dialog";
import type { TrainingSession } from "@/features/training/types/training.types";
import { confirmSessionAdaptationProposalAction } from "../actions/confirm-session-adaptation-proposal.action";
import type {
  SessionAdaptationProposalResponse,
  SessionAdaptationRequest,
} from "../types/adaptive-training.types";

type ConfirmationState =
  | { status: "confirming" | "error" | "idle" | "stale" }
  | { session: TrainingSession; status: "active-session" };

type AdaptiveTrainingConfirmationSheetProps = {
  dayName: string;
  hasChanges: boolean;
  onInvalidate: () => void;
  onRegenerate: () => Promise<void>;
  proposal: SessionAdaptationProposalResponse;
  request: SessionAdaptationRequest;
};

export function AdaptiveTrainingConfirmationSheet({
  dayName,
  hasChanges,
  onInvalidate,
  onRegenerate,
  proposal,
  request,
}: AdaptiveTrainingConfirmationSheetProps) {
  return (
    <AdaptiveTrainingConfirmationController
      dayName={dayName}
      hasChanges={hasChanges}
      key={`${proposal.proposalId}:${proposal.proposalHash}`}
      onInvalidate={onInvalidate}
      onRegenerate={onRegenerate}
      proposal={proposal}
      request={request}
    />
  );
}

function AdaptiveTrainingConfirmationController({
  dayName,
  hasChanges,
  onInvalidate,
  onRegenerate,
  proposal,
  request,
}: AdaptiveTrainingConfirmationSheetProps) {
  const router = useRouter();
  const { invalidateSession } = useTrainingProfileGate();
  const requestInFlightRef = useRef(false);
  const [open, setOpen] = useState(false);
  const [state, setState] = useState<ConfirmationState>({ status: "idle" });

  const isNotFeasible = proposal.feasibility === "NotFeasible";
  const isConfirming = state.status === "confirming";
  const isStale = state.status === "stale";

  if (isNotFeasible) {
    return null;
  }

  const adaptedExerciseCount = proposal.adaptedExercises.length;
  const adaptedTotalSets = proposal.adaptedExercises.reduce(
    (sum, exercise) => sum + exercise.sets,
    0,
  );

  function handleUnauthenticated() {
    invalidateSession();
    router.replace("/login");
  }

  function handleOpen() {
    if (state.status === "error") {
      setState({ status: "idle" });
    }
    setOpen(true);
  }

  function handleClose() {
    if (requestInFlightRef.current) return;
    setOpen(false);
    if (isStale) {
      onInvalidate();
    }
  }

  async function confirmProposal() {
    if (requestInFlightRef.current || isStale) return;

    requestInFlightRef.current = true;
    setState({ status: "confirming" });

    try {
      const result = await confirmSessionAdaptationProposalAction(
        proposal.proposalId,
        proposal.proposalHash,
        request,
      );

      if (result.status === "unauthenticated") {
        handleUnauthenticated();
        return;
      }

      if (result.status === "stale") {
        setState({ status: "stale" });
        return;
      }

      if (result.status === "active-session") {
        setOpen(false);
        setState({ session: result.session, status: "active-session" });
        return;
      }

      if (result.status === "ready") {
        if (!result.confirmation.sessionId) {
          setState({ status: "error" });
          return;
        }

        router.push("/training");
        return;
      }

      setState({ status: "error" });
    } catch {
      setState({ status: "error" });
    } finally {
      requestInFlightRef.current = false;
    }
  }

  function handleRegenerate() {
    setOpen(false);
    void onRegenerate();
  }

  const footer = isStale ? (
    <Button
      fullWidth
      onClick={handleRegenerate}
      size="lg"
      variant="primary"
    >
      <RefreshCw aria-hidden="true" strokeWidth={2} />
      Generar nueva adaptación
    </Button>
  ) : (
    <div className="flex flex-col gap-2">
      <Button
        fullWidth
        isLoading={isConfirming}
        onClick={() => void confirmProposal()}
        size="lg"
        variant="primary"
      >
        {!isConfirming ? <Play aria-hidden="true" strokeWidth={2} /> : null}
        {isConfirming
          ? "Iniciando entrenamiento..."
          : state.status === "error"
            ? "Reintentar inicio"
            : "Confirmar e iniciar"}
      </Button>
      <Button
        disabled={isConfirming}
        fullWidth
        onClick={handleClose}
        size="md"
        variant="ghost"
      >
        Volver a revisar
      </Button>
    </div>
  );

  return (
    <>
      <Button
        fullWidth
        onClick={handleOpen}
        size="lg"
        variant="primary"
      >
        <Play aria-hidden="true" strokeWidth={2} />
        {hasChanges ? "Usar sesión adaptada" : "Usar esta sesión"}
      </Button>

      <BottomSheet
        closeLabel="Cerrar confirmación"
        dismissible={!isConfirming}
        footer={footer}
        onClose={handleClose}
        open={open}
        title={isStale ? "La propuesta cambió" : "¿Empezamos a entrenar?"}
      >
        {isStale ? (
          <Alert variant="warning">
            Tu rutina activa, perfil o equipamiento cambiaron desde que se preparó esta propuesta. Generá una nueva adaptación antes de comenzar.
          </Alert>
        ) : (
          <div className="space-y-4">
            <div className="rounded-card border border-border bg-surface p-4">
              <p className="text-[0.8125rem] font-medium leading-5 text-text-muted">
                Sesión de hoy
              </p>
              <p className="mt-0.5 font-brand text-lg font-semibold leading-6 text-text-primary">
                {dayName}
              </p>
              <dl className="mt-3 grid grid-cols-3 gap-3 border-t border-border/70 pt-3">
                <div className="min-w-0">
                  <dt className="text-[0.8125rem] text-text-muted">Duración est.</dt>
                  <dd className="mt-0.5 font-brand text-base font-bold text-text-primary tabular-data">
                    ~{formatDuration(proposal.adaptedDurationSeconds)}
                  </dd>
                </div>
                <div className="min-w-0">
                  <dt className="text-[0.8125rem] text-text-muted">Ejercicios</dt>
                  <dd className="mt-0.5 font-brand text-base font-bold text-text-primary tabular-data">
                    {adaptedExerciseCount}
                  </dd>
                </div>
                <div className="min-w-0">
                  <dt className="text-[0.8125rem] text-text-muted">Series</dt>
                  <dd className="mt-0.5 font-brand text-base font-bold text-text-primary tabular-data">
                    {adaptedTotalSets}
                  </dd>
                </div>
              </dl>
            </div>

            {proposal.feasibility === "FeasibleWithChanges" ? (
              <Alert variant="warning">
                Esta planificación incluye ajustes para las condiciones de hoy. Revisalos antes de iniciar si todavía no los viste.
              </Alert>
            ) : null}

            <div className="space-y-2 text-sm leading-6 text-text-secondary">
              <p className="font-medium text-text-primary">
                Se iniciará un entrenamiento con esta planificación.
              </p>
              <p>
                Los cambios se aplicarán únicamente a esta sesión. Tu rutina original se conservará intacta.
              </p>
            </div>

            {state.status === "error" ? (
              <Alert variant="error">
                No pudimos confirmar el inicio del entrenamiento. Podés reintentar sin perder esta propuesta ni duplicar la sesión.
              </Alert>
            ) : null}
          </div>
        )}
      </BottomSheet>

      {state.status === "active-session" ? (
        <ActiveSessionRecoveryDialog
          onClose={() => setState({ status: "idle" })}
          onResolved={() => setState({ status: "idle" })}
          onUnauthenticated={handleUnauthenticated}
          session={state.session}
        />
      ) : null}
    </>
  );
}

function formatDuration(totalSeconds: number): string {
  const safeSeconds = Math.max(0, Math.round(totalSeconds));
  const minutes = Math.floor(safeSeconds / 60);
  const seconds = safeSeconds % 60;

  if (minutes === 0) return `${seconds} s`;
  if (seconds === 0) return `${minutes} min`;
  return `${minutes} min ${seconds} s`;
}
