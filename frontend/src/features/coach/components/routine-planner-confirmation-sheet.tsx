"use client";

import { ArrowRight, Check, Pencil, RefreshCw } from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useRef, useState } from "react";
import { Alert } from "@/components/ui/alert";
import { BottomSheet } from "@/components/ui/bottom-sheet";
import { Button, buttonClassName } from "@/components/ui/button";
import { CoachEyes } from "@/components/ui/coach-eyes";
import { useTrainingProfileGate } from "@/features/training-profile/gate/training-profile-gate";
import { confirmRoutinePlannerProposalAction } from "../actions/confirm-routine-planner-proposal.action";
import type {
  RoutinePlannerConfirmationResponse,
  RoutinePlannerProposalResponse,
} from "../types/routine-planner.types";

// Matches ConfirmRoutineProposalCommandHandler.RoutineName in backend.
const GENERATED_ROUTINE_NAME = "Rutina Entrenate Coach";

type ConfirmationState =
  | { status: "confirming" | "error" | "idle" | "stale" }
  | {
      confirmation: RoutinePlannerConfirmationResponse;
      status: "success";
    };

type RoutinePlannerConfirmationSheetProps = {
  onRegenerate: () => Promise<void>;
  proposal: RoutinePlannerProposalResponse;
};

export function RoutinePlannerConfirmationSheet({
  onRegenerate,
  proposal,
}: RoutinePlannerConfirmationSheetProps) {
  return (
    <RoutinePlannerConfirmationController
      key={`${proposal.proposalId}:${proposal.proposalHash}`}
      onRegenerate={onRegenerate}
      proposal={proposal}
    />
  );
}

function RoutinePlannerConfirmationController({
  onRegenerate,
  proposal,
}: RoutinePlannerConfirmationSheetProps) {
  const router = useRouter();
  const { invalidateSession } = useTrainingProfileGate();
  const requestInFlightRef = useRef(false);
  const [open, setOpen] = useState(false);
  const [state, setState] = useState<ConfirmationState>({ status: "idle" });

  const totalDays = proposal.days.length;
  const totalExerciseOccurrences = proposal.days.reduce(
    (sum, day) => sum + day.exercises.length,
    0,
  );
  const totalSets = proposal.days.reduce(
    (sum, day) =>
      sum + day.exercises.reduce((daySum, exercise) => daySum + exercise.sets, 0),
    0,
  );

  if (proposal.feasibility === "NotFeasible") {
    return (
      <div className="space-y-3">
        <Alert title="Esta propuesta no se puede guardar todavía" variant="error">
          Con las restricciones actuales no se pudo completar una rutina válida. Ajustá tu perfil o equipamiento y volvé a generar una propuesta.
        </Alert>
        <div className="flex flex-col gap-2 sm:flex-row">
          <Link
            className={buttonClassName({
              fullWidth: true,
              size: "lg",
              variant: "primary",
            })}
            href="/profile"
          >
            <Pencil aria-hidden="true" strokeWidth={2} />
            Editar mi perfil
          </Link>
          <Button
            fullWidth
            onClick={() => void onRegenerate()}
            size="lg"
            variant="secondary"
          >
            <RefreshCw aria-hidden="true" strokeWidth={2} />
            Volver a generar
          </Button>
        </div>
      </div>
    );
  }

  function handleTriggerClick() {
    if (state.status === "success") {
      router.push(`/routines/${encodeURIComponent(state.confirmation.routineId)}`);
      return;
    }

    if (state.status === "error") {
      setState({ status: "idle" });
    }
    setOpen(true);
  }

  function handleClose() {
    if (requestInFlightRef.current) return;
    setOpen(false);
  }

  async function confirmProposal() {
    if (requestInFlightRef.current || state.status === "stale") return;

    requestInFlightRef.current = true;
    setState({ status: "confirming" });

    try {
      const result = await confirmRoutinePlannerProposalAction(
        proposal.proposalId,
        proposal.proposalHash,
      );

      if (result.status === "unauthenticated") {
        invalidateSession();
        router.replace("/login");
        return;
      }

      if (result.status === "stale") {
        setState({ status: "stale" });
        return;
      }

      if (result.status === "ready") {
        setState({
          confirmation: result.confirmation,
          status: "success",
        });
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

  const isConfirming = state.status === "confirming";
  const isSuccess = state.status === "success";
  const isStale = state.status === "stale";

  const sheetTitle = isSuccess
    ? state.confirmation.createdNow
      ? "¡Tu rutina está lista!"
      : "Esta rutina ya estaba guardada"
    : isStale
      ? "La propuesta cambió"
      : "¿Guardamos tu rutina?";

  const footer = isSuccess ? (
    <Button
      fullWidth
      onClick={() =>
        router.push(`/routines/${encodeURIComponent(state.confirmation.routineId)}`)
      }
      size="lg"
      variant="primary"
    >
      Ver mi rutina
      <ArrowRight aria-hidden="true" strokeWidth={2} />
    </Button>
  ) : isStale ? (
    <Button
      fullWidth
      onClick={handleRegenerate}
      size="lg"
      variant="primary"
    >
      <RefreshCw aria-hidden="true" strokeWidth={2} />
      Generar nueva propuesta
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
        {!isConfirming ? <Check aria-hidden="true" strokeWidth={2.2} /> : null}
        {isConfirming
          ? "Guardando rutina..."
          : state.status === "error"
            ? "Reintentar guardado"
            : "Guardar y activar rutina"}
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
        onClick={handleTriggerClick}
        size="lg"
        variant="primary"
      >
        {isSuccess ? (
          <>
            Ver mi rutina
            <ArrowRight aria-hidden="true" strokeWidth={2} />
          </>
        ) : (
          <>
            <Check aria-hidden="true" strokeWidth={2.2} />
            Usar esta rutina
          </>
        )}
      </Button>

      <BottomSheet
        closeLabel="Cerrar confirmación"
        dismissible={!isConfirming}
        footer={footer}
        onClose={handleClose}
        open={open}
        title={sheetTitle}
      >
        {isSuccess ? (
          <div aria-live="polite" className="flex flex-col items-center py-2 text-center">
            <CoachEyes
              ambientMotion={false}
              expression={state.confirmation.createdNow ? "joy" : "neutral"}
              gesture={
                state.confirmation.createdNow
                  ? { gesture: "celebrate", id: state.confirmation.routineId }
                  : null
              }
              operationalState="available"
              size={76}
            />
            <p className="mt-4 font-brand text-lg font-semibold leading-6 text-text-primary">
              {GENERATED_ROUTINE_NAME}
            </p>
            <p className="mt-2 max-w-sm text-sm leading-6 text-text-secondary">
              {state.confirmation.createdNow
                ? state.confirmation.isActive
                  ? "Se creó tu nueva rutina y ya quedó activa para entrenar."
                  : "Se creó tu nueva rutina correctamente."
                : state.confirmation.isActive
                  ? "Confirmamos tu propuesta existente; tu rutina sigue activa y lista para entrenar."
                  : "Confirmamos tu propuesta existente en tus rutinas."}
            </p>
          </div>
        ) : isStale ? (
          <Alert variant="warning">
            Tu perfil, equipamiento o los datos usados para generar esta propuesta cambiaron. Generá una nueva propuesta antes de guardarla.
          </Alert>
        ) : (
          <div className="space-y-4">
            <div className="rounded-card border border-border bg-surface p-4">
              <p className="text-[0.8125rem] font-medium leading-5 text-text-muted">
                Propuesta vigente
              </p>
              <p className="mt-0.5 font-brand text-lg font-semibold leading-6 text-text-primary">
                {GENERATED_ROUTINE_NAME}
              </p>
              <dl className="mt-3 grid grid-cols-3 gap-3 border-t border-border/70 pt-3">
                <div className="min-w-0">
                  <dt className="text-[0.8125rem] text-text-muted">Días</dt>
                  <dd className="mt-0.5 font-brand text-base font-bold text-text-primary tabular-data">
                    {totalDays}
                  </dd>
                </div>
                <div className="min-w-0">
                  <dt className="text-[0.8125rem] text-text-muted">Ejercicios</dt>
                  <dd className="mt-0.5 font-brand text-base font-bold text-text-primary tabular-data">
                    {totalExerciseOccurrences}
                  </dd>
                </div>
                <div className="min-w-0">
                  <dt className="text-[0.8125rem] text-text-muted">Series</dt>
                  <dd className="mt-0.5 font-brand text-base font-bold text-text-primary tabular-data">
                    {totalSets}
                  </dd>
                </div>
              </dl>
            </div>

            {proposal.feasibility === "FeasibleWithWarnings" ? (
              <Alert variant="warning">
                Esta propuesta incluye observaciones del planificador. Revisalas antes de guardar si todavía no las viste.
              </Alert>
            ) : null}

            <div className="space-y-2 text-sm leading-6 text-text-secondary">
              <p className="font-medium text-text-primary">
                Se creará una rutina nueva y quedará activa.
              </p>
              <p>
                Si ya tenés una rutina activa, no se eliminará: se conservará como inactiva. Podés editar la rutina después de guardarla.
              </p>
            </div>

            {state.status === "error" ? (
              <Alert variant="error">
                No pudimos confirmar el guardado de la rutina. Podés reintentar sin perder la propuesta ni duplicarla.
              </Alert>
            ) : null}
          </div>
        )}
      </BottomSheet>
    </>
  );
}
