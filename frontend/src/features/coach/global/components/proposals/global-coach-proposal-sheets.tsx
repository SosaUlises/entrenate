"use client";

import { AlertTriangle, Check, Play, Trash2 } from "lucide-react";
import { Alert } from "@/components/ui/alert";
import { BottomSheet } from "@/components/ui/bottom-sheet";
import { Button } from "@/components/ui/button";
import type { GlobalCoachProposalType } from "../../types/global-coach.types";

export type GlobalProposalConfirmSheetProps = {
  open: boolean;
  type: GlobalCoachProposalType;
  isNoChangesAdaptation?: boolean;
  isUncertainRetry?: boolean;
  isSubmitting: boolean;
  errorMessage: string | null;
  onClose: () => void;
  onConfirm: () => void;
};

export function GlobalProposalConfirmSheet({
  open,
  type,
  isNoChangesAdaptation = false,
  isUncertainRetry = false,
  isSubmitting,
  errorMessage,
  onClose,
  onConfirm,
}: GlobalProposalConfirmSheetProps) {
  const isRoutine = type === "PlanificacionRutina";

  const title = isUncertainRetry
    ? "¿Reintentar la confirmación?"
    : isRoutine
      ? "¿Activamos tu nueva rutina?"
      : "¿Empezamos a entrenar?";

  const description = isUncertainRetry
    ? "No pudimos confirmar el resultado del intento anterior. Si todavía no se completó y la propuesta sigue vigente, este reintento puede ejecutar la operación ahora."
    : isRoutine
      ? "Esta rutina quedará activa. Si tenés una rutina anterior, se desactivará, pero seguirá guardada."
      : isNoChangesAdaptation
        ? "Se iniciará la sesión con tu entrenamiento original sin modificaciones. Tu rutina original permanecerá intacta."
        : "Se iniciará una sesión con los ajustes que acabás de revisar. Tu rutina original permanecerá intacta.";

  const ctaLabel = isUncertainRetry
    ? "Reintentar confirmación"
    : isRoutine
      ? "Confirmar y activar"
      : "Confirmar e iniciar";

  const secondaryLabel = isUncertainRetry ? "Volver sin confirmar" : "Volver a revisar";

  return (
    <BottomSheet
      description={description}
      onClose={() => {
        if (!isSubmitting) onClose();
      }}
      open={open}
      title={title}
    >
      <div className="space-y-4">
        {isUncertainRetry ? (
          <Alert title="Esta acción puede crear el recurso deportivo" variant="warning">
            Si solo querés verificar si ya se completó sin ejecutar una nueva confirmación, cerrá este diálogo y usá «Comprobar estado».
          </Alert>
        ) : null}

        {errorMessage ? (
          <Alert variant="error">{errorMessage}</Alert>
        ) : null}

        <div className="space-y-2.5 pt-1">
          <Button
            disabled={isSubmitting}
            fullWidth
            isLoading={isSubmitting}
            onClick={onConfirm}
            size="lg"
            variant="primary"
          >
            {isUncertainRetry ? (
              <AlertTriangle aria-hidden="true" size={18} strokeWidth={2} />
            ) : isRoutine ? (
              <Check aria-hidden="true" size={18} strokeWidth={2.2} />
            ) : (
              <Play aria-hidden="true" size={18} strokeWidth={2} />
            )}
            <span>{isSubmitting ? "Confirmando..." : ctaLabel}</span>
          </Button>

          <Button
            disabled={isSubmitting}
            fullWidth
            onClick={onClose}
            size="md"
            variant="ghost"
          >
            {secondaryLabel}
          </Button>
        </div>
      </div>
    </BottomSheet>
  );
}

export type GlobalProposalCancelSheetProps = {
  open: boolean;
  isSubmitting: boolean;
  errorMessage: string | null;
  onClose: () => void;
  onConfirmCancel: () => void;
};

export function GlobalProposalCancelSheet({
  open,
  isSubmitting,
  errorMessage,
  onClose,
  onConfirmCancel,
}: GlobalProposalCancelSheetProps) {
  return (
    <BottomSheet
      description="La propuesta ya no podrá confirmarse. Tus rutinas y entrenamientos existentes no se modificarán."
      onClose={() => {
        if (!isSubmitting) onClose();
      }}
      open={open}
      title="¿Cancelar esta propuesta?"
    >
      <div className="space-y-4">
        {errorMessage ? (
          <Alert variant="error">{errorMessage}</Alert>
        ) : null}

        <div className="space-y-2.5 pt-1">
          <Button
            disabled={isSubmitting}
            fullWidth
            isLoading={isSubmitting}
            onClick={onConfirmCancel}
            size="lg"
            variant="destructive"
          >
            <Trash2 aria-hidden="true" size={18} strokeWidth={2} />
            <span>{isSubmitting ? "Cancelando..." : "Cancelar propuesta"}</span>
          </Button>

          <Button
            disabled={isSubmitting}
            fullWidth
            onClick={onClose}
            size="md"
            variant="ghost"
          >
            Volver
          </Button>
        </div>
      </div>
    </BottomSheet>
  );
}
