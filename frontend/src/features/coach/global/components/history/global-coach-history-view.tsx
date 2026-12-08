"use client";

import {
  AlertCircle,
  ArrowLeft,
  MessageSquare,
  Plus,
  Trash2,
} from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { Alert } from "@/components/ui/alert";
import { BottomSheet } from "@/components/ui/bottom-sheet";
import { Button, buttonClassName } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
import { useTrainingProfileGate } from "@/features/training-profile/gate/training-profile-gate";
import { cn } from "@/lib/class-names";
import { env } from "@/lib/env";
import {
  deleteGlobalCoachConversationAction,
  getGlobalCoachTurnsAction,
  listGlobalCoachConversationsPageAction,
} from "../../actions/global-coach.actions";
import type { GlobalCoachConversationSummary } from "../../types/global-coach.types";
import {
  DELETE_CONVERSATION_CONFLICT_COPY,
  dedupeConversationsById,
  formatConversationActivityLabel,
  getConversationDisplayTitle,
  groupConversationsByLocalRecency,
} from "../../utils/global-coach-history";
import { clearComposerDraft } from "../../utils/global-coach-composer-draft";
import {
  isAllowedHistoryReturnRoute,
  isValidUuid,
} from "../../utils/global-coach-validation";

const HISTORY_PAGE_SIZE = 20;

export type GlobalCoachHistoryViewProps = {
  returnTo?: string | null;
  activeConversationId?: string | null;
};

type DeleteFeedback = {
  conversationId: string;
  kind: "conflict" | "error";
  message: string;
};

export function GlobalCoachHistoryView({
  returnTo = null,
  activeConversationId = null,
}: GlobalCoachHistoryViewProps) {
  const router = useRouter();
  const { invalidateSession } = useTrainingProfileGate();

  const isEnabled = env.globalCoachEnabled;
  const safeReturnTo = isAllowedHistoryReturnRoute(returnTo) ? returnTo : "/home";
  const safeActiveId = isValidUuid(activeConversationId)
    ? activeConversationId
    : null;

  const [items, setItems] = useState<GlobalCoachConversationSummary[]>([]);
  const [hasMore, setHasMore] = useState(false);
  const [nextCursor, setNextCursor] = useState<string | null>(null);
  const [isLoadingInitial, setIsLoadingInitial] = useState(isEnabled);
  const [isLoadingMore, setIsLoadingMore] = useState(false);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [loadMoreError, setLoadMoreError] = useState<string | null>(null);

  const [pendingDelete, setPendingDelete] =
    useState<GlobalCoachConversationSummary | null>(null);
  const [isDeleting, setIsDeleting] = useState(false);
  const [deleteFeedback, setDeleteFeedback] = useState<DeleteFeedback | null>(null);

  const requestEpochRef = useRef(0);
  const loadingMoreRef = useRef(false);
  const deletingRef = useRef(false);

  const handleUnauthenticated = useCallback(() => {
    invalidateSession();
    router.replace("/login");
  }, [invalidateSession, router]);

  const applyFirstPageResult = useCallback(
    (
      epoch: number,
      result: Awaited<ReturnType<typeof listGlobalCoachConversationsPageAction>>,
    ) => {
      if (requestEpochRef.current !== epoch) return;

      if (result.status === "unauthenticated") {
        handleUnauthenticated();
        return;
      }

      if (result.status === "ready") {
        setItems(dedupeConversationsById(result.data.items));
        setHasMore(result.data.hasMore);
        setNextCursor(result.data.nextCursor);
        setLoadError(null);
        setLoadMoreError(null);
        setIsLoadingInitial(false);
        return;
      }

      setLoadError("No pudimos cargar tus conversaciones.");
      setIsLoadingInitial(false);
    },
    [handleUnauthenticated],
  );

  const loadFirstPage = useCallback(async () => {
    if (!isEnabled) return;

    const epoch = ++requestEpochRef.current;
    setIsLoadingInitial(true);
    setLoadError(null);
    setLoadMoreError(null);

    const result = await listGlobalCoachConversationsPageAction({
      limit: HISTORY_PAGE_SIZE,
    });

    applyFirstPageResult(epoch, result);
  }, [applyFirstPageResult, isEnabled]);

  useEffect(() => {
    if (!isEnabled) return;
    const epoch = ++requestEpochRef.current;

    void listGlobalCoachConversationsPageAction({
      limit: HISTORY_PAGE_SIZE,
    }).then(
      (result) => applyFirstPageResult(epoch, result),
      () => {
        if (requestEpochRef.current === epoch) {
          setLoadError("No pudimos cargar tus conversaciones.");
          setIsLoadingInitial(false);
        }
      },
    );
  }, [applyFirstPageResult, isEnabled]);

  const handleLoadMore = useCallback(async () => {
    if (!hasMore || !nextCursor || loadingMoreRef.current) return;

    loadingMoreRef.current = true;
    setIsLoadingMore(true);
    setLoadMoreError(null);
    const epoch = requestEpochRef.current;

    try {
      const result = await listGlobalCoachConversationsPageAction({
        limit: HISTORY_PAGE_SIZE,
        cursor: nextCursor,
      });

      if (requestEpochRef.current !== epoch) return;

      if (result.status === "unauthenticated") {
        handleUnauthenticated();
        return;
      }

      if (result.status === "ready") {
        setItems((prev) =>
          dedupeConversationsById([...prev, ...result.data.items]),
        );
        setHasMore(result.data.hasMore);
        setNextCursor(result.data.nextCursor);
        return;
      }

      setLoadMoreError("No pudimos cargar más conversaciones. Intentá nuevamente.");
    } finally {
      loadingMoreRef.current = false;
      if (requestEpochRef.current === epoch) {
        setIsLoadingMore(false);
      }
    }
  }, [handleUnauthenticated, hasMore, nextCursor]);

  const handleConfirmDelete = useCallback(async () => {
    if (!pendingDelete || deletingRef.current) return;

    const target = pendingDelete;
    deletingRef.current = true;
    setIsDeleting(true);
    setDeleteFeedback(null);

    try {
      const result = await deleteGlobalCoachConversationAction(
        target.conversationId,
      );

      if (result.status === "unauthenticated") {
        handleUnauthenticated();
        return;
      }

      if (result.status === "ready" || result.status === "not-found") {
        clearComposerDraft(target.conversationId);
        setItems((prev) =>
          prev.filter((c) => c.conversationId !== target.conversationId),
        );
        setPendingDelete(null);
        return;
      }

      if (result.status === "conflict") {
        setPendingDelete(null);
        setDeleteFeedback({
          conversationId: target.conversationId,
          kind: "conflict",
          message: DELETE_CONVERSATION_CONFLICT_COPY,
        });
        return;
      }

      // Uncertain / network failure: verify authoritatively by conversationId (GET /turns?pageSize=1)
      // because absence from page 1 of the list is NOT proof of deletion for older conversations.
      setPendingDelete(null);
      const verify = await getGlobalCoachTurnsAction(target.conversationId, {
        pageSize: 1,
      });
      if (verify.status === "unauthenticated") {
        handleUnauthenticated();
        return;
      }
      if (verify.status === "not-found") {
        clearComposerDraft(target.conversationId);
        setItems((prev) =>
          prev.filter((c) => c.conversationId !== target.conversationId),
        );
        return;
      }
      if (verify.status === "ready") {
        setDeleteFeedback({
          conversationId: target.conversationId,
          kind: "error",
          message:
            "No pudimos eliminar esta conversación. Intentá nuevamente.",
        });
        return;
      }

      setDeleteFeedback({
        conversationId: target.conversationId,
        kind: "error",
        message:
          "No pudimos verificar si se eliminó la conversación. Actualizá e intentá de nuevo.",
      });
    } finally {
      deletingRef.current = false;
      setIsDeleting(false);
    }
  }, [handleUnauthenticated, pendingDelete]);

  const handleBack = useCallback(() => {
    router.push(safeReturnTo);
  }, [router, safeReturnTo]);

  const grouped = useMemo(() => groupConversationsByLocalRecency(items), [items]);

  if (!isEnabled) {
    return (
      <div className="flex min-h-dvh flex-col bg-background text-text-primary">
        <header className="border-b border-border/70 bg-background px-4 pt-[max(0.75rem,env(safe-area-inset-top))] pb-3 min-[360px]:px-5">
          <div className="mx-auto flex w-full max-w-[40rem] items-center gap-2">
            <button
              aria-label="Volver al inicio"
              className="flex size-11 items-center justify-center rounded-control-sm text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-interactive hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus"
              onClick={() => router.push("/home")}
              type="button"
            >
              <ArrowLeft aria-hidden="true" size={20} strokeWidth={2} />
            </button>
            <h1 className="font-brand text-xl font-semibold text-text-primary">
              Conversaciones
            </h1>
          </div>
        </header>
        <div className="mx-auto flex w-full max-w-md flex-1 flex-col items-center justify-center px-5 py-10 text-center">
          <div className="w-full space-y-5 rounded-container border border-border bg-surface-elevated p-5">
            <h2 className="font-brand text-lg font-semibold text-text-primary">
              Historial de conversaciones no habilitado
            </h2>
            <p className="text-sm leading-6 text-text-secondary">
              Esta experiencia todavía no está activa en este entorno. Podés
              seguir usando todas las herramientas desde el inicio.
            </p>
            <Link
              className={buttonClassName({
                fullWidth: true,
                size: "lg",
                variant: "primary",
              })}
              href="/home"
            >
              Volver al inicio
            </Link>
          </div>
        </div>
      </div>
    );
  }

  const renderGroup = (
    label: string,
    groupItems: GlobalCoachConversationSummary[],
  ) => {
    if (groupItems.length === 0) return null;

    return (
      <section aria-label={label} className="space-y-1.5">
        <h2 className="px-1 text-[0.8125rem] font-semibold tracking-wide text-text-muted">
          {label}
        </h2>
        <ul className="divide-y divide-border/60 border-y border-border/60">
          {groupItems.map((conversation) => {
            const title = getConversationDisplayTitle(conversation);
            const activityLabel = formatConversationActivityLabel(
              conversation.lastActivityAtUtc,
            );
            const isActive =
              safeActiveId !== null &&
              conversation.conversationId === safeActiveId;

            return (
              <li
                className={cn(
                  "flex items-center gap-2 transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)]",
                  isActive ? "bg-surface-elevated/70" : "hover:bg-surface-elevated/40",
                )}
                key={conversation.conversationId}
              >
                <Link
                  className="flex min-h-[3.75rem] min-w-0 flex-1 items-start gap-3 py-3 pl-2 pr-1 focus-visible:outline-2 focus-visible:outline-offset-[-2px] focus-visible:outline-focus"
                  href={`/coach/c/${conversation.conversationId}`}
                >
                  <span
                    aria-hidden="true"
                    className={cn(
                      "mt-0.5 flex size-5 shrink-0 items-center justify-center",
                      isActive ? "text-text-primary" : "text-text-muted",
                    )}
                  >
                    <MessageSquare size={17} strokeWidth={1.9} />
                  </span>
                  <span className="min-w-0 flex-1">
                    <span className="line-clamp-2 block break-words text-[0.9375rem] font-medium leading-[1.35] text-text-primary">
                      {title}
                    </span>
                    <span className="mt-1 flex items-center gap-2 text-[0.8125rem] leading-4 text-text-muted tabular-data">
                      <span>{activityLabel}</span>
                      {isActive ? (
                        <span className="text-text-secondary">· Actual</span>
                      ) : null}
                    </span>
                  </span>
                </Link>

                <button
                  aria-label={`Eliminar conversación: ${title}`}
                  className="mr-0.5 flex size-11 shrink-0 items-center justify-center rounded-control-sm text-text-muted transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-interactive hover:text-error focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus disabled:pointer-events-none disabled:opacity-45"
                  disabled={isDeleting}
                  onClick={() => {
                    setDeleteFeedback(null);
                    setPendingDelete(conversation);
                  }}
                  type="button"
                >
                  <Trash2 aria-hidden="true" size={18} strokeWidth={1.9} />
                </button>
              </li>
            );
          })}
        </ul>
      </section>
    );
  };

  return (
    <div className="flex min-h-dvh flex-col bg-background text-text-primary">
      <header className="sticky top-0 z-10 border-b border-border/70 bg-background/95 px-4 pt-[max(0.75rem,env(safe-area-inset-top))] pb-3 backdrop-blur-sm min-[360px]:px-5">
        <div className="mx-auto flex w-full max-w-[40rem] items-center justify-between gap-3">
          <div className="flex min-w-0 items-center gap-2">
            <button
              aria-label="Volver"
              className="flex size-11 shrink-0 items-center justify-center rounded-control-sm text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-interactive hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none"
              onClick={handleBack}
              type="button"
            >
              <ArrowLeft aria-hidden="true" size={20} strokeWidth={2} />
            </button>
            <h1 className="truncate font-brand text-[1.25rem] font-semibold leading-tight text-text-primary">
              Conversaciones
            </h1>
          </div>
        </div>
      </header>

      <main className="mx-auto flex w-full max-w-[40rem] flex-1 flex-col gap-6 px-4 pt-5 pb-[calc(2rem+env(safe-area-inset-bottom))] min-[360px]:px-5">
        <div>
          <Link
            className={cn(
              buttonClassName({
                fullWidth: true,
                size: "md",
                variant: "primary",
              }),
              "min-h-[3.125rem] gap-2",
            )}
            href="/coach/new"
          >
            <Plus aria-hidden="true" size={19} strokeWidth={2.2} />
            <span>Nueva conversación</span>
          </Link>
        </div>

        {deleteFeedback ? (
          <Alert variant={deleteFeedback.kind === "conflict" ? "warning" : "error"}>
            <div className="space-y-2">
              <p>{deleteFeedback.message}</p>
              {deleteFeedback.kind === "conflict" ? (
                <Link
                  className="inline-flex min-h-11 items-center text-sm font-semibold text-text-primary underline underline-offset-4 hover:text-thermal-accent focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus"
                  href={`/coach/c/${deleteFeedback.conversationId}`}
                >
                  Abrir conversación
                </Link>
              ) : null}
            </div>
          </Alert>
        ) : null}

        {isLoadingInitial ? (
          <div
            aria-label="Cargando conversaciones"
            className="space-y-3"
            role="status"
          >
            <Skeleton className="h-4 w-16" rounded="sm" />
            <div className="divide-y divide-border/60 border-y border-border/60">
              {[0, 1, 2, 3].map((idx) => (
                <div className="flex items-center justify-between gap-3 py-3.5 px-2" key={idx}>
                  <div className="min-w-0 flex-1 space-y-2">
                    <Skeleton className="h-4 w-4/5" rounded="sm" />
                    <Skeleton className="h-3.5 w-20" rounded="sm" />
                  </div>
                  <Skeleton className="size-9 shrink-0" rounded="sm" />
                </div>
              ))}
            </div>
          </div>
        ) : loadError ? (
          <div className="flex flex-1 flex-col items-center justify-center py-10 text-center">
            <div className="w-full max-w-sm space-y-4 rounded-container border border-border bg-surface-elevated p-5">
              <div className="flex flex-col items-center gap-2">
                <span
                  aria-hidden="true"
                  className="flex size-11 items-center justify-center rounded-full bg-error/12 text-error"
                >
                  <AlertCircle size={22} strokeWidth={2} />
                </span>
                <p className="text-[0.9375rem] font-medium text-text-primary">
                  No pudimos cargar tus conversaciones
                </p>
              </div>
              <Button
                fullWidth
                onClick={() => void loadFirstPage()}
                size="md"
                type="button"
                variant="secondary"
              >
                Reintentar
              </Button>
            </div>
          </div>
        ) : items.length === 0 ? (
          <div className="flex flex-1 flex-col items-center justify-center py-12 text-center">
            <div className="max-w-xs space-y-2">
              <span
                aria-hidden="true"
                className="mx-auto mb-3 flex size-12 items-center justify-center rounded-full bg-surface-elevated text-text-muted"
              >
                <MessageSquare size={22} strokeWidth={1.8} />
              </span>
              <h2 className="font-brand text-lg font-semibold text-text-primary">
                Empecemos a conversar
              </h2>
              <p className="text-sm leading-6 text-text-secondary">
                Tus conversaciones con el Coach aparecerán acá.
              </p>
            </div>
          </div>
        ) : (
          <div className="space-y-6">
            {renderGroup("Hoy", grouped.today)}
            {renderGroup("Anteriores", grouped.earlier)}

            {loadMoreError ? (
              <Alert variant="error">{loadMoreError}</Alert>
            ) : null}

            {hasMore ? (
              <div className="pt-1">
                <Button
                  disabled={isLoadingMore}
                  fullWidth
                  isLoading={isLoadingMore}
                  onClick={() => void handleLoadMore()}
                  size="md"
                  type="button"
                  variant="secondary"
                >
                  Cargar más conversaciones
                </Button>
              </div>
            ) : null}
          </div>
        )}

        <footer className="mt-auto pt-4 text-center">
          <p className="text-[0.8125rem] leading-5 text-text-muted">
            Tus conversaciones se conservan durante 90 días de inactividad, salvo
            operaciones pendientes de resolución.
          </p>
        </footer>
      </main>

      <BottomSheet
        description="Se eliminarán los mensajes y las propuestas de esta conversación. Tus rutinas y entrenamientos guardados se conservarán."
        footer={
          <div className="flex flex-col gap-2.5">
            <Button
              disabled={isDeleting}
              fullWidth
              isLoading={isDeleting}
              onClick={() => void handleConfirmDelete()}
              size="lg"
              type="button"
              variant="destructive"
            >
              Eliminar conversación
            </Button>
            <Button
              disabled={isDeleting}
              fullWidth
              onClick={() => setPendingDelete(null)}
              size="md"
              type="button"
              variant="secondary"
            >
              Conservar conversación
            </Button>
          </div>
        }
        onClose={() => {
          if (!isDeleting) {
            setPendingDelete(null);
          }
        }}
        open={pendingDelete !== null}
        title="¿Eliminar esta conversación?"
      >
        <p className="text-[0.8125rem] leading-5 text-text-muted">
          Esta acción no se puede deshacer.
        </p>
      </BottomSheet>
    </div>
  );
}
