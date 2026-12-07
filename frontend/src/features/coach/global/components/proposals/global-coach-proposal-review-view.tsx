"use client";

import {
  AlertTriangle,
  ArrowLeft,
  ArrowRight,
  Check,
  Play,
  RefreshCw,
  Trash2,
} from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useEffect, useRef, useState } from "react";
import { Alert } from "@/components/ui/alert";
import { Button, buttonClassName } from "@/components/ui/button";
import { CoachEyes } from "@/components/ui/coach-eyes";
import { Spinner } from "@/components/ui/spinner";
import { AdaptiveTrainingProposalBody } from "@/features/coach/components/adaptive-training-proposal-review";
import { RoutinePlannerProposalBody } from "@/features/coach/components/routine-planner-proposal-preview";
import { getActiveTrainingSessionAction } from "@/features/training/actions/training.actions";
import { ActiveSessionRecoveryDialog } from "@/features/training/components/active-session-recovery-dialog";
import type { TrainingSession } from "@/features/training/types/training.types";
import { cn } from "@/lib/class-names";
import {
  cancelGlobalCoachProposalAction,
  confirmGlobalCoachProposalAction,
  getGlobalCoachProposalAction,
} from "../../actions/global-coach.actions";
import type {
  GlobalCoachProposalConfirmationResponse,
  GlobalCoachProposalDetail,
} from "../../types/global-coach.types";
import { env } from "@/lib/env";
import {
  getProposalActionPermissions,
  isAdaptationProposalWithoutChanges,
} from "../../utils/global-coach-proposal-validation";
import {
  getProposalStatusPresentation,
  type ProposalStatusTone,
} from "../../utils/global-coach-structured";
import {
  isAllowedGlobalCoachRoute,
  isValidUuid,
} from "../../utils/global-coach-validation";
import {
  GlobalProposalCancelSheet,
  GlobalProposalConfirmSheet,
} from "./global-coach-proposal-sheets";

const STATUS_BADGE_CLASSES: Record<ProposalStatusTone, string> = {
  thermal: "border-thermal-accent/40 bg-thermal-accent/12 text-thermal-accent",
  neutral: "border-border-strong bg-surface-active/60 text-text-secondary",
  success: "border-success/40 bg-success/12 text-success",
  warning: "border-warning/40 bg-warning/12 text-warning",
};

type LoadState =
  | { status: "loading" }
  | { status: "disabled" }
  | { status: "not_found" }
  | { status: "error"; message: string; retryable: boolean }
  | { status: "ready"; detail: GlobalCoachProposalDetail };

type SheetMode =
  | "none"
  | "confirm"
  | "uncertain_retry"
  | "cancel";

export function GlobalCoachProposalReviewView({
  conversationId,
  proposalId,
}: {
  conversationId: string;
  proposalId: string;
}) {
  const router = useRouter();
  const enabled = env.globalCoachEnabled;
  const hasValidIds = isValidUuid(conversationId) && isValidUuid(proposalId);
  const backHref = isValidUuid(conversationId) ? `/coach/c/${conversationId}` : "/home";

  const [loadState, setLoadState] = useState<LoadState>(() => {
    if (!enabled) return { status: "disabled" };
    if (!hasValidIds) return { status: "not_found" };
    return { status: "loading" };
  });

  const [sheetMode, setSheetMode] = useState<SheetMode>("none");
  const [isPrechecking, setIsPrechecking] = useState(false);
  const [isCheckingStatus, setIsCheckingStatus] = useState(false);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [sheetError, setSheetError] = useState<string | null>(null);
  const [bannerNotice, setBannerNotice] = useState<{
    variant: "info" | "warning" | "error";
    title: string;
    message: string;
  } | null>(null);
  const [justExecuted, setJustExecuted] =
    useState<GlobalCoachProposalConfirmationResponse | null>(null);
  const [uncertainNetworkLoss, setUncertainNetworkLoss] = useState(false);
  const [activeSessionConflict, setActiveSessionConflict] =
    useState<TrainingSession | null>(null);

  const requestEpochRef = useRef(0);
  const inFlightRef = useRef(false);

  const fetchProposalDetail = useCallback(async () => {
    if (!enabled || !hasValidIds) return null;
    const epoch = ++requestEpochRef.current;

    const result = await getGlobalCoachProposalAction(conversationId, proposalId);
    if (requestEpochRef.current !== epoch) return null;

    if (result.status === "unauthenticated") {
      router.replace("/login");
      return null;
    }

    if (result.status === "not-found") {
      setLoadState({ status: "not_found" });
      return null;
    }

    if (result.status === "conflict") {
      setLoadState({
        status: "error",
        message: result.message,
        retryable: result.retryable,
      });
      return null;
    }

    if (result.status === "error") {
      setLoadState({
        status: "error",
        message: result.message,
        retryable: result.retryable,
      });
      return null;
    }

    setLoadState({ status: "ready", detail: result.data });
    setUncertainNetworkLoss(false);
    return result.data;
  }, [conversationId, enabled, hasValidIds, proposalId, router]);

  useEffect(() => {
    if (!enabled || !hasValidIds) return;
    let active = true;
    const epoch = ++requestEpochRef.current;

    void getGlobalCoachProposalAction(conversationId, proposalId).then((result) => {
      if (!active || requestEpochRef.current !== epoch) return;

      if (result.status === "unauthenticated") {
        router.replace("/login");
        return;
      }

      if (result.status === "not-found") {
        setLoadState({ status: "not_found" });
        return;
      }

      if (result.status === "conflict" || result.status === "error") {
        setLoadState({
          status: "error",
          message: result.message,
          retryable: result.retryable,
        });
        return;
      }

      setLoadState({ status: "ready", detail: result.data });
      setUncertainNetworkLoss(false);
    });

    return () => {
      active = false;
    };
  }, [conversationId, enabled, hasValidIds, proposalId, router]);

  const handleCheckStatusOnly = useCallback(async () => {
    if (inFlightRef.current) return;
    inFlightRef.current = true;
    setIsCheckingStatus(true);
    setBannerNotice(null);

    try {
      const refreshed = await fetchProposalDetail();
      if (!refreshed) return;

      if (refreshed.status === "Ejecutada") {
        setBannerNotice({
          variant: "info",
          title: "Operación verificada",
          message: "Confirmamos que esta propuesta ya fue ejecutada correctamente.",
        });
      } else if (refreshed.status === "Expirada") {
        setBannerNotice({
          variant: "warning",
          title: "Propuesta vencida",
          message: "El tiempo para confirmar venció y no se aplicaron cambios.",
        });
      } else if (refreshed.status === "ResultadoIncierto") {
        setBannerNotice({
          variant: "warning",
          title: "Resultado todavía pendiente de verificación",
          message:
            "Aún no pudimos confirmar si el intento anterior se completó. Podés volver a comprobar el estado o autorizar un reintento explícito.",
        });
      }
    } finally {
      inFlightRef.current = false;
      setIsCheckingStatus(false);
    }
  }, [fetchProposalDetail]);

  const handleOpenConfirmWithPrecheck = useCallback(
    async (mode: "confirm" | "uncertain_retry") => {
      if (inFlightRef.current || loadState.status !== "ready") return;
      const currentDetail = loadState.detail;

      inFlightRef.current = true;
      setIsPrechecking(true);
      setBannerNotice(null);
      setSheetError(null);

      try {
        const refreshed = await fetchProposalDetail();
        if (!refreshed) return;

        if (
          refreshed.proposalId !== currentDetail.proposalId ||
          refreshed.proposalHash !== currentDetail.proposalHash
        ) {
          setBannerNotice({
            variant: "warning",
            title: "La propuesta cambió",
            message:
              "Revisá nuevamente el detalle actualizado antes de confirmar.",
          });
          return;
        }

        const perms = getProposalActionPermissions(refreshed);
        if (mode === "confirm" && !perms.canConfirm) {
          const statusInfo = getProposalStatusPresentation(refreshed.status);
          setBannerNotice({
            variant: "warning",
            title: statusInfo.label,
            message: statusInfo.description,
          });
          return;
        }

        if (mode === "uncertain_retry" && !perms.canExplicitRetryAfterUncertain) {
          const statusInfo = getProposalStatusPresentation(refreshed.status);
          setBannerNotice({
            variant: refreshed.status === "Ejecutada" ? "info" : "warning",
            title: statusInfo.label,
            message: statusInfo.description,
          });
          return;
        }

        setSheetMode(mode);
      } finally {
        inFlightRef.current = false;
        setIsPrechecking(false);
      }
    },
    [fetchProposalDetail, loadState],
  );

  const handleConfirmExecution = useCallback(async () => {
    if (inFlightRef.current || loadState.status !== "ready") return;
    const currentDetail = loadState.detail;
    const epoch = ++requestEpochRef.current;

    inFlightRef.current = true;
    setIsSubmitting(true);
    setSheetError(null);
    setBannerNotice(null);

    try {
      const result = await confirmGlobalCoachProposalAction(
        conversationId,
        proposalId,
      );

      if (requestEpochRef.current !== epoch) return;

      if (result.status === "unauthenticated") {
        router.replace("/login");
        return;
      }

      if (result.status === "ready") {
        setSheetMode("none");
        setJustExecuted(result.data);
        setUncertainNetworkLoss(false);
        router.refresh();
        void fetchProposalDetail();
        return;
      }

      // Conflict (409): check active training session for adaptation proposals first
      if (result.status === "conflict") {
        setSheetMode("none");

        if (currentDetail.type === "AdaptacionSesion") {
          const activeResult = await getActiveTrainingSessionAction();
          if (activeResult.status === "success" && activeResult.data) {
            setActiveSessionConflict(activeResult.data);
            return;
          }
        }

        const refreshed = await fetchProposalDetail();
        const statusInfo = refreshed
          ? getProposalStatusPresentation(refreshed.status)
          : null;
        setBannerNotice({
          variant: "warning",
          title: statusInfo?.label ?? "No pudimos confirmar la propuesta",
          message:
            statusInfo?.description ??
            "El estado de la propuesta cambió. Revisá la información actualizada.",
        });
        return;
      }

      if (result.status === "not-found") {
        setSheetMode("none");
        setLoadState({ status: "not_found" });
        return;
      }

      // Network / timeout / 5xx uncertainty: NEVER claim no changes were made
      if (
        result.kind === "network" ||
        result.kind === "provider_timeout" ||
        result.kind === "provider_unavailable" ||
        result.kind === "unknown"
      ) {
        setSheetMode("none");
        setUncertainNetworkLoss(true);
        setBannerNotice({
          variant: "warning",
          title: "No pudimos confirmar si la operación se completó",
          message:
            "Perdimos la respuesta antes de recibir confirmación. Usá «Comprobar estado» para verificar qué ocurrió sin ejecutar una nueva acción.",
        });
        return;
      }

      setSheetError(result.message);
    } finally {
      inFlightRef.current = false;
      setIsSubmitting(false);
    }
  }, [conversationId, fetchProposalDetail, loadState, proposalId, router]);

  const handleCancelExecution = useCallback(async () => {
    if (inFlightRef.current || loadState.status !== "ready") return;
    const epoch = ++requestEpochRef.current;

    inFlightRef.current = true;
    setIsSubmitting(true);
    setSheetError(null);
    setBannerNotice(null);

    try {
      const result = await cancelGlobalCoachProposalAction(
        conversationId,
        proposalId,
      );

      if (requestEpochRef.current !== epoch) return;

      if (result.status === "unauthenticated") {
        router.replace("/login");
        return;
      }

      if (result.status === "ready") {
        setSheetMode("none");
        await fetchProposalDetail();
        setBannerNotice({
          variant: "info",
          title: "Propuesta cancelada",
          message:
            "La propuesta fue cancelada. Tus rutinas y entrenamientos no se modificaron.",
        });
        return;
      }

      if (result.status === "conflict") {
        setSheetMode("none");
        const refreshed = await fetchProposalDetail();
        const statusInfo = refreshed
          ? getProposalStatusPresentation(refreshed.status)
          : null;
        setBannerNotice({
          variant: "warning",
          title: statusInfo?.label ?? "La propuesta cambió de estado",
          message:
            statusInfo?.description ??
            "No fue posible cancelar la propuesta porque su estado ya cambió.",
        });
        return;
      }

      if (result.status === "not-found") {
        setSheetMode("none");
        setLoadState({ status: "not_found" });
        return;
      }

      setSheetError(result.message);
    } finally {
      inFlightRef.current = false;
      setIsSubmitting(false);
    }
  }, [conversationId, fetchProposalDetail, loadState, proposalId, router]);

  // --- Shell Header ---
  const isRoutine =
    loadState.status === "ready" &&
    loadState.detail.type === "PlanificacionRutina";
  const headerLabel =
    loadState.status === "ready"
      ? isRoutine
        ? "Propuesta de rutina"
        : "Adaptación propuesta"
      : "Revisión de propuesta";

  const coachExpression = justExecuted
    ? "joy"
    : loadState.status === "error" ||
        loadState.status === "not_found" ||
        (loadState.status === "ready" &&
          (!loadState.detail.isFeasible ||
            loadState.detail.hasInvalidReviewablePayload ||
            loadState.detail.status === "ResultadoIncierto"))
      ? "concern"
      : loadState.status === "loading" || isSubmitting
        ? "concentration"
        : "neutral";

  return (
    <div className="mx-auto flex min-h-[100dvh] w-full max-w-[600px] flex-col bg-background px-5 pb-10 pt-3">
      {/* Immersive top header */}
      <header className="flex items-center justify-between border-b border-border/60 pb-3">
        <Link
          aria-label="Volver a la conversación"
          className="inline-flex size-11 items-center justify-center rounded-full text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-elevated hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none"
          href={backHref}
        >
          <ArrowLeft aria-hidden="true" size={20} strokeWidth={2} />
        </Link>

        <div className="flex flex-col items-center">
          <CoachEyes
            ambientMotion={!isSubmitting && loadState.status !== "loading"}
            expression={coachExpression}
            operationalState={
              loadState.status === "loading" || isSubmitting
                ? "processing"
                : "available"
            }
            size={40}
          />
          <span className="mt-1 text-[0.75rem] font-semibold leading-4 text-text-muted">
            {headerLabel}
          </span>
        </div>

        <div aria-hidden="true" className="size-11" />
      </header>

      {/* Body */}
      <main className="flex-1 pt-5">
        {loadState.status === "disabled" ? (
          <section className="rounded-container border border-border bg-surface-elevated p-5 text-center">
            <h1 className="font-brand text-xl font-semibold text-text-primary">
              Revisión no disponible
            </h1>
            <p className="mt-2 text-sm leading-6 text-text-secondary">
              Esta experiencia todavía no está habilitada en tu entorno.
            </p>
            <Link
              className={cn(
                buttonClassName({ fullWidth: true, size: "lg", variant: "primary" }),
                "mt-5",
              )}
              href="/home"
            >
              Volver al inicio
            </Link>
          </section>
        ) : null}

        {loadState.status === "loading" ? (
          <div
            aria-live="polite"
            className="mt-12 flex flex-col items-center text-center"
            role="status"
          >
            <Spinner className="size-6 text-primary" label="Cargando propuesta" />
            <p className="mt-3 text-sm font-medium text-text-secondary">
              Recuperando el detalle de tu propuesta...
            </p>
          </div>
        ) : null}

        {loadState.status === "not_found" ? (
          <section className="rounded-container border border-border bg-surface-elevated p-5 text-center">
            <h1 className="font-brand text-xl font-semibold text-text-primary">
              Propuesta no disponible
            </h1>
            <p className="mt-2 text-sm leading-6 text-text-secondary">
              No encontramos esta propuesta o la conversación ya no está disponible.
            </p>
            <Link
              className={cn(
                buttonClassName({ fullWidth: true, size: "lg", variant: "primary" }),
                "mt-5",
              )}
              href={backHref}
            >
              Volver a la conversación
            </Link>
          </section>
        ) : null}

        {loadState.status === "error" ? (
          <section className="rounded-container border border-border bg-surface-elevated p-5">
            <h1 className="font-brand text-xl font-semibold text-text-primary">
              No pudimos cargar la propuesta
            </h1>
            <Alert className="mt-4" variant="error">
              {loadState.message}
            </Alert>
            <div className="mt-5 space-y-2.5">
              {loadState.retryable ? (
                <Button
                  fullWidth
                  onClick={() => {
                    setLoadState({ status: "loading" });
                    void fetchProposalDetail();
                  }}
                  size="lg"
                  variant="primary"
                >
                  <RefreshCw aria-hidden="true" size={18} strokeWidth={2} />
                  Reintentar
                </Button>
              ) : null}
              <Link
                className={buttonClassName({ fullWidth: true, size: "md", variant: "ghost" })}
                href={backHref}
              >
                Volver a la conversación
              </Link>
            </div>
          </section>
        ) : null}

        {/* Verified fresh execution result */}
        {justExecuted ? (
          <ExecutionSuccessView
            backHref={backHref}
            confirmation={justExecuted}
          />
        ) : loadState.status === "ready" ? (
          <ProposalDetailContent
            backHref={backHref}
            bannerNotice={bannerNotice}
            detail={loadState.detail}
            isCheckingStatus={isCheckingStatus}
            isPrechecking={isPrechecking}
            onCheckStatus={() => void handleCheckStatusOnly()}
            onOpenCancel={() => {
              setSheetError(null);
              setSheetMode("cancel");
            }}
            onOpenConfirm={() => void handleOpenConfirmWithPrecheck("confirm")}
            onOpenUncertainRetry={() =>
              void handleOpenConfirmWithPrecheck("uncertain_retry")
            }
            uncertainNetworkLoss={uncertainNetworkLoss}
          />
        ) : null}
      </main>

      {/* Dedicated Global Coach Confirmation / Cancel BottomSheets */}
      {loadState.status === "ready" ? (
        <>
          <GlobalProposalConfirmSheet
            errorMessage={sheetError}
            isNoChangesAdaptation={
              loadState.detail.type === "AdaptacionSesion" &&
              isAdaptationProposalWithoutChanges(loadState.detail.adaptationProposal)
            }
            isSubmitting={isSubmitting}
            isUncertainRetry={sheetMode === "uncertain_retry"}
            onClose={() => setSheetMode("none")}
            onConfirm={() => void handleConfirmExecution()}
            open={sheetMode === "confirm" || sheetMode === "uncertain_retry"}
            type={loadState.detail.type}
          />
          <GlobalProposalCancelSheet
            errorMessage={sheetError}
            isSubmitting={isSubmitting}
            onClose={() => setSheetMode("none")}
            onConfirmCancel={() => void handleCancelExecution()}
            open={sheetMode === "cancel"}
          />
        </>
      ) : null}

      {/* Reused ActiveSessionRecoveryDialog for 409 active-session conflicts */}
      {activeSessionConflict ? (
        <ActiveSessionRecoveryDialog
          onClose={() => setActiveSessionConflict(null)}
          onResolved={() => {
            setActiveSessionConflict(null);
            // Never assume proposal is still valid after context change: re-fetch!
            void fetchProposalDetail();
          }}
          onUnauthenticated={() => router.replace("/login")}
          session={activeSessionConflict}
        />
      ) : null}
    </div>
  );
}

function ExecutionSuccessView({
  backHref,
  confirmation,
}: {
  backHref: string;
  confirmation: GlobalCoachProposalConfirmationResponse;
}) {
  const isRoutine = confirmation.type === "PlanificacionRutina";
  const safeRoute = isAllowedGlobalCoachRoute(confirmation.route)
    ? confirmation.route
    : isRoutine
      ? `/routines/${confirmation.createdResourceId}`
      : "/training";

  return (
    <section className="mt-4 space-y-6">
      <div className="rounded-container border border-border bg-surface-elevated p-5 text-center sm:p-6">
        <div className="mx-auto flex size-12 items-center justify-center rounded-full border border-success/40 bg-success/12 text-success">
          <Check aria-hidden="true" size={24} strokeWidth={2.4} />
        </div>

        <h1 className="mt-4 font-brand text-[1.5rem] font-semibold leading-[1.2] text-text-primary">
          {isRoutine ? "¡Nueva rutina lista!" : "¡Entrenamiento iniciado!"}
        </h1>
        <p className="mt-2 text-sm leading-6 text-text-secondary">
          {isRoutine
            ? "Tu plan quedó guardado y activo."
            : "La sesión adaptada ya está en curso. Tu rutina original permanece intacta."}
        </p>

        <div className="mt-6 space-y-2.5">
          <Link
            className={buttonClassName({ fullWidth: true, size: "lg", variant: "primary" })}
            href={safeRoute}
          >
            {isRoutine ? (
              <>
                <span>Ver mi rutina</span>
                <ArrowRight aria-hidden="true" size={18} strokeWidth={2} />
              </>
            ) : (
              <>
                <Play aria-hidden="true" size={18} strokeWidth={2} />
                <span>Continuar sesión</span>
              </>
            )}
          </Link>

          <Link
            className={buttonClassName({ fullWidth: true, size: "md", variant: "ghost" })}
            href={backHref}
          >
            Volver al Coach
          </Link>
        </div>
      </div>
    </section>
  );
}

function ProposalDetailContent({
  backHref,
  bannerNotice,
  detail,
  isCheckingStatus,
  isPrechecking,
  onCheckStatus,
  onOpenCancel,
  onOpenConfirm,
  onOpenUncertainRetry,
  uncertainNetworkLoss,
}: {
  backHref: string;
  bannerNotice: {
    variant: "info" | "warning" | "error";
    title: string;
    message: string;
  } | null;
  detail: GlobalCoachProposalDetail;
  isCheckingStatus: boolean;
  isPrechecking: boolean;
  onCheckStatus: () => void;
  onOpenCancel: () => void;
  onOpenConfirm: () => void;
  onOpenUncertainRetry: () => void;
  uncertainNetworkLoss: boolean;
}) {
  const isRoutine = detail.type === "PlanificacionRutina";
  const isNoChangesAdaptation =
    !isRoutine && isAdaptationProposalWithoutChanges(detail.adaptationProposal);
  const statusInfo = getProposalStatusPresentation(detail.status);
  const perms = getProposalActionPermissions(detail);

  const safeExecutionRoute =
    detail.executionResult && isAllowedGlobalCoachRoute(detail.executionResult.route)
      ? detail.executionResult.route
      : detail.createdResourceId && isRoutine
        ? `/routines/${detail.createdResourceId}`
        : null;

  const headingTitle = isRoutine
    ? "Revisá tu rutina"
    : isNoChangesAdaptation
      ? "Tu entrenamiento"
      : "Revisá tu adaptación";

  return (
    <div className="space-y-6">
      {/* Status header */}
      <div className="space-y-2">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <span
            className={cn(
              "inline-flex items-center rounded-full border px-2.5 py-0.5 text-[0.75rem] font-semibold leading-4",
              STATUS_BADGE_CLASSES[statusInfo.tone],
            )}
          >
            {statusInfo.label}
          </span>
        </div>

        <h1 className="font-brand text-[1.5rem] font-semibold leading-[1.22] text-text-primary">
          {headingTitle}
        </h1>
        <p className="text-sm leading-5 text-text-secondary">
          {statusInfo.description}
        </p>
      </div>

      {/* Transient feedback banner */}
      {bannerNotice ? (
        <Alert title={bannerNotice.title} variant={bannerNotice.variant}>
          {bannerNotice.message}
        </Alert>
      ) : null}

      {/* Historical Executed resource access (truthful: does not assume still active) */}
      {detail.status === "Ejecutada" && safeExecutionRoute ? (
        <section className="rounded-card border border-success/35 bg-surface-elevated p-4">
          <p className="text-sm font-semibold text-text-primary">
            {isRoutine
              ? "Esta rutina ya fue guardada."
              : "Esta adaptación ya fue iniciada anteriormente."}
          </p>
          <p className="mt-1 text-[0.8125rem] leading-5 text-text-secondary">
            {isRoutine
              ? "Podés abrir la rutina creada para consultar su estado actual."
              : "No se iniciará una nueva sesión desde una propuesta ya ejecutada."}
          </p>
          {isRoutine ? (
            <Link
              className="mt-3 inline-flex min-h-11 items-center gap-1.5 text-sm font-semibold text-text-primary transition-colors hover:text-thermal-accent"
              href={safeExecutionRoute}
            >
              <span>Ver rutina creada</span>
              <ArrowRight aria-hidden="true" size={16} strokeWidth={2} />
            </Link>
          ) : null}
        </section>
      ) : null}

      {/* Incompatible payload fallback (preserves known status, never enables confirm) */}
      {detail.hasInvalidReviewablePayload ? (
        <Alert title="No pudimos mostrar el detalle completo" variant="warning">
          El formato de esta propuesta no es compatible con esta versión de la pantalla.
          No se habilitaron acciones de confirmación. Volvé a la conversación si necesitás
          pedir una nueva propuesta.
        </Alert>
      ) : isRoutine && detail.routineProposal ? (
        <RoutinePlannerProposalBody proposal={detail.routineProposal} />
      ) : !isRoutine && detail.adaptationProposal ? (
        <AdaptiveTrainingProposalBody
          dayName={isNoChangesAdaptation ? "Sesión de hoy" : "Sesión adaptada"}
          isNoChanges={isNoChangesAdaptation}
          proposal={detail.adaptationProposal}
        />
      ) : null}

      {/* Action footer: Primary Ceramic -> Secondary Neutral -> Tertiary Destructive text */}
      <div className="space-y-2.5 border-t border-border/70 pt-5">
        {perms.canConfirm && !uncertainNetworkLoss ? (
          <Button
            disabled={isPrechecking}
            fullWidth
            isLoading={isPrechecking}
            onClick={onOpenConfirm}
            size="lg"
            variant="primary"
          >
            {isRoutine ? (
              <Check aria-hidden="true" size={18} strokeWidth={2.2} />
            ) : (
              <Play aria-hidden="true" size={18} strokeWidth={2} />
            )}
            <span>
              {isPrechecking
                ? "Verificando estado..."
                : isRoutine
                  ? "Guardar y activar rutina"
                  : "Iniciar entrenamiento"}
            </span>
          </Button>
        ) : null}

        {perms.canCheckStatus || uncertainNetworkLoss ? (
          <Button
            disabled={isCheckingStatus}
            fullWidth
            isLoading={isCheckingStatus}
            onClick={onCheckStatus}
            size="lg"
            variant="primary"
          >
            <RefreshCw aria-hidden="true" size={18} strokeWidth={2} />
            <span>{isCheckingStatus ? "Comprobando..." : "Comprobar estado"}</span>
          </Button>
        ) : null}

        {perms.canExplicitRetryAfterUncertain && !uncertainNetworkLoss ? (
          <Button
            disabled={isPrechecking}
            fullWidth
            isLoading={isPrechecking}
            onClick={onOpenUncertainRetry}
            size="md"
            variant="secondary"
          >
            <AlertTriangle aria-hidden="true" size={17} strokeWidth={2} />
            <span>Reintentar confirmación</span>
          </Button>
        ) : null}

        <Link
          className={buttonClassName({ fullWidth: true, size: "md", variant: "secondary" })}
          href={backHref}
        >
          Volver a la conversación
        </Link>

        {perms.canCancel && !uncertainNetworkLoss ? (
          <button
            className="inline-flex min-h-11 w-full items-center justify-center gap-2 rounded-control-sm px-3 text-sm font-semibold text-error/90 transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-error/10 hover:text-error focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus disabled:pointer-events-none disabled:opacity-50 motion-reduce:transition-none"
            disabled={isPrechecking}
            onClick={onOpenCancel}
            type="button"
          >
            <Trash2 aria-hidden="true" size={16} strokeWidth={2} />
            <span>Cancelar propuesta</span>
          </button>
        ) : null}

        {perms.canConfirm && !uncertainNetworkLoss ? (
          <p className="pt-1 text-center text-[0.8125rem] leading-5 text-text-muted">
            Todavía no se realizaron cambios en tu entrenamiento.
          </p>
        ) : null}
      </div>
    </div>
  );
}
