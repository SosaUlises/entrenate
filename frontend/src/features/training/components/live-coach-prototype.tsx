"use client";

import {
  AlertCircle,
  ArrowRight,
  Keyboard,
  Maximize2,
  Mic,
  Minimize2,
  RotateCcw,
  Square,
  Volume2,
  VolumeX,
  X,
} from "lucide-react";
import { useEffect, useRef, useState, type FormEvent, type MouseEvent } from "react";
import { AudioWaveform } from "@/components/ui/audio-waveform";
import { Button } from "@/components/ui/button";
import { CoachEyes } from "@/components/ui/coach-eyes";
import { VoiceMicButton } from "@/components/ui/voice-mic-button";
import { useAuthenticatedUser } from "@/features/auth/context/authenticated-user-context";
import { respondLiveCoachAction } from "@/features/coach/actions/respond-live-coach.action";
import { evaluateLiveCoachProactiveAction } from "@/features/coach/actions/evaluate-live-coach-proactive.action";
import {
  cancelLiveCoachPendingActionRequest,
  confirmLiveCoachPendingAction,
} from "@/features/coach/actions/live-coach-pending-action.actions";
import { transcribeLiveAudioAction } from "@/features/coach/actions/transcribe-live-audio.action";
import { getCoachProviderMessage, isCoachProviderMessage } from "@/features/coach/coach-provider-errors";
import type {
  LiveCoachClientSnapshot,
  LiveCoachClientAction,
  LiveCoachPendingAction,
  LiveCoachRespondResponse,
  LiveCoachProactiveSuggestion,
} from "@/features/coach/types/live-coach.types";
import { cn } from "@/lib/class-names";
import {
  formatCaptureClock,
  mapLiveCoachVisualState,
  parsePendingSetSummary,
} from "../live-coach-presentation";
import { formatRestClock } from "../rest-timer-state";
import { getFirstMissingTarget } from "../training-position";
import type { TrainingSession } from "../types/training.types";
import { LiveAdaptationPreviewContent } from "./live-adaptation-preview";
import styles from "./live-coach-prototype.module.css";

type LiveCoachState =
  | "idle"
  | "requestingPermission"
  | "listening"
  | "transcribing"
  | "answering"
  | "speaking"
  | "success"
  | "error";

type RetryIntent =
  | { kind: "record" }
  | { inputKind: "audio" | "text"; kind: "respond"; question: string };

const pendingActionLabels: Record<
  LiveCoachPendingAction["type"],
  { cancel: string; confirm: string }
> = {
  ApplyPrescriptionAdaptation: {
    cancel: "Mantener sesión",
    confirm: "Aplicar ajuste",
  },
  ApplyCombinedAdaptation: {
    cancel: "Mantener sesión",
    confirm: "Aplicar ajuste",
  },
  ApplyPerformanceAdaptation: {
    cancel: "Mantener sesión",
    confirm: "Aplicar ajuste",
  },
  ApplyFatigueAdaptation: {
    cancel: "Mantener sesión",
    confirm: "Aplicar ajuste",
  },
  ApplyTimeConstraintAdaptation: {
    cancel: "Mantener sesión",
    confirm: "Aplicar ajuste",
  },
  ReactivateExercise: {
    cancel: "Cancelar",
    confirm: "Reactivar ejercicio",
  },
  RegisterCurrentSet: {
    cancel: "Cancelar",
    confirm: "Registrar serie",
  },
  SkipCurrentExercise: {
    cancel: "Cancelar",
    confirm: "Saltar ejercicio",
  },
};

function isAdaptationPendingAction(type: LiveCoachPendingAction["type"]) {
  return type === "ApplyTimeConstraintAdaptation"
    || type === "ApplyFatigueAdaptation"
    || type === "ApplyPerformanceAdaptation"
    || type === "ApplyCombinedAdaptation"
    || type === "ApplyPrescriptionAdaptation";
}

function getInvalidPendingActionMessage(
  type: LiveCoachPendingAction["type"],
  status: "conflict" | "expired" | "not-found",
): string {
  const action = isAdaptationPendingAction(type)
    ? "este ajuste"
    : type === "SkipCurrentExercise"
      ? "este salto del ejercicio"
      : type === "ReactivateExercise"
        ? "esta reactivación del ejercicio"
        : "este registro de la serie";

  if (status === "expired") {
    return `La confirmación de ${action} venció. Volvé a pedírmelo.`;
  }
  if (status === "not-found") {
    return `La confirmación de ${action} ya no está disponible. Volvé a pedírmelo.`;
  }
  return `La sesión cambió desde que preparé ${action}. Volvé a pedírmelo.`;
}

function getVisibleErrorMessage(message: string | null): string {
  if (!message) return "Intentá nuevamente.";
  if (isCoachProviderMessage(message)) return message;

  if (
    message === "Tu sesión cambió desde que preparé el ajuste. Pedímelo de nuevo y lo recalculo." ||
    message === "Ese ajuste ya venció. Pedímelo de nuevo y lo recalculo." ||
    message === "Ese ajuste ya no está disponible. Pedímelo de nuevo y lo recalculo."
  ) {
    return message;
  }

  const normalized = message.toLocaleLowerCase("es");
  if (
    normalized.includes("la sesión cambió") ||
    normalized.includes("la confirmación")
  ) return message;
  if (normalized.includes("sesión activa")) return "No encontré una sesión activa.";
  if (normalized.includes("permiso") || normalized.includes("micrófono")) {
    return "Revisá el acceso al micrófono e intentá de nuevo.";
  }
  if (normalized.includes("audio") || normalized.includes("grabación")) {
    return "No pude escuchar el audio. Intentá de nuevo.";
  }

  return "No pude completar la consulta. Intentá de nuevo.";
}

function getBestSupportedMimeType(): string {
  if (typeof window === "undefined" || typeof MediaRecorder === "undefined") {
    return "";
  }
  const candidates = [
    "audio/webm;codecs=opus",
    "audio/mp4",
    "audio/aac",
    "audio/ogg;codecs=opus",
    "audio/webm",
  ];
  for (const candidate of candidates) {
    if (MediaRecorder.isTypeSupported(candidate)) {
      return candidate;
    }
  }
  return "";
}

function getAudioFileExtension(mimeType: string): string {
  const clean = mimeType.toLowerCase();
  if (clean.includes("mp4") || clean.includes("aac")) return "audio.mp4";
  if (clean.includes("ogg")) return "audio.ogg";
  if (clean.includes("wav")) return "audio.wav";
  return "audio.webm";
}

type LiveCoachPrototypeProps = {
  isTrainingInputDirty?: boolean;
  session?: TrainingSession | null;
  visibleExerciseSessionId?: string | null;
  onSessionUpdated?: (
    session: TrainingSession,
    clientAction?: LiveCoachClientAction | null,
  ) => boolean;
  onClientAction?: (
    action: LiveCoachClientAction,
    updatedSession?: TrainingSession | null,
  ) => boolean;
  restTimer?: {
    isActive: boolean;
    remainingSeconds: number | null;
    sourceExerciseSessionId: string | null;
    startedAtUtc: string | null;
  };
  triggerVariant?: "header" | "dock";
};

export function LiveCoachPrototype({ isTrainingInputDirty = false, onClientAction, onSessionUpdated, restTimer, session, triggerVariant = "header", visibleExerciseSessionId }: LiveCoachPrototypeProps) {
  const { userId } = useAuthenticatedUser();
  const voicePreferenceKey = `entrenate.live_coach.voice_enabled:${userId}`;
  const dialogRef = useRef<HTMLDialogElement>(null);
  const [state, setState] = useState<LiveCoachState>("idle");
  const [transcript, setTranscript] = useState<string | null>(null);
  const [coachResponse, setCoachResponse] = useState<LiveCoachRespondResponse | null>(null);
  const [pendingAction, setPendingAction] = useState<LiveCoachPendingAction | null>(null);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [voiceError, setVoiceError] = useState<string | null>(null);
  const [textInput, setTextInput] = useState("");
  const [showTextInput, setShowTextInput] = useState(false);
  const [actionPending, setActionPending] = useState(false);
  const [actionError, setActionError] = useState<string | null>(null);
  const [retryIntent, setRetryIntent] = useState<RetryIntent | null>(null);
  const [proactiveEvaluation, setProactiveEvaluation] = useState<{
    workKey: string;
    suggestion: LiveCoachProactiveSuggestion;
  } | null>(null);
  const [proactivePulse, setProactivePulse] = useState(0);
  const [voiceEnabled, setVoiceEnabled] = useState(() => {
    if (typeof window === "undefined") return true;
    try {
      const saved = localStorage.getItem(voicePreferenceKey);
      return saved !== null ? saved === "true" : true;
    } catch {
      return true;
    }
  });

  useEffect(() => {
    try {
      localStorage.removeItem("entrenate.live_coach.voice_enabled");
    } catch {
      // Browser storage is optional.
    }
  }, []);

  const [isImmersive, setIsImmersive] = useState(false);
  const [audioLevel, setAudioLevel] = useState(0);
  const [captureSeconds, setCaptureSeconds] = useState(0);

  const streamRef = useRef<MediaStream | null>(null);
  const recorderRef = useRef<MediaRecorder | null>(null);
  const chunksRef = useRef<Blob[]>([]);
  const timerRef = useRef<NodeJS.Timeout | null>(null);
  const captureClockRef = useRef<NodeJS.Timeout | null>(null);
  const audioContextRef = useRef<AudioContext | null>(null);
  const rafRef = useRef<number | null>(null);
  const startTimeRef = useRef<number>(0);
  const captureGenerationRef = useRef(0);
  const recordingStartPendingRef = useRef(false);
  const interactionSnapshotRef = useRef<LiveCoachClientSnapshot | null>(null);
  const interactionGenerationRef = useRef(0);
  const appliedClientActionsRef = useRef<Set<string>>(new Set());

  const audioRef = useRef<HTMLAudioElement | null>(null);
  const currentAudioUrlRef = useRef<string | null>(null);
  const speechAbortRef = useRef<AbortController | null>(null);

  function stopAudio(reason?: string) {
    void reason;
    speechAbortRef.current?.abort();
    speechAbortRef.current = null;
    if (audioRef.current) {
      const audio = audioRef.current;
      audioRef.current = null;
      audio.onplay = null;
      audio.onplaying = null;
      audio.onpause = null;
      audio.onended = null;
      audio.onerror = null;
      audio.onabort = null;
      audio.onemptied = null;
      audio.pause();
      audio.src = "";
    }
    if (currentAudioUrlRef.current) {
      URL.revokeObjectURL(currentAudioUrlRef.current);
      currentAudioUrlRef.current = null;
    }
  }

  function cleanupMedia() {
    captureGenerationRef.current += 1;
    recordingStartPendingRef.current = false;
    if (timerRef.current) {
      clearTimeout(timerRef.current);
      timerRef.current = null;
    }
    if (captureClockRef.current) {
      clearInterval(captureClockRef.current);
      captureClockRef.current = null;
    }
    if (rafRef.current !== null) {
      cancelAnimationFrame(rafRef.current);
      rafRef.current = null;
    }
    if (audioContextRef.current) {
      const ctx = audioContextRef.current;
      audioContextRef.current = null;
      void ctx.close().catch(() => {});
    }
    setAudioLevel(0);
    setCaptureSeconds(0);
    const recorder = recorderRef.current;
    recorderRef.current = null;
    if (recorder) {
      recorder.ondataavailable = null;
      recorder.onerror = null;
      recorder.onstop = null;
    }
    if (recorder && recorder.state !== "inactive") {
      try {
        recorder.stop();
      } catch {
        // ignore if already stopped
      }
    }
    if (streamRef.current) {
      streamRef.current.getTracks().forEach((track) => track.stop());
      streamRef.current = null;
    }
    chunksRef.current = [];
  }

  useEffect(() => {
    return () => {
      cleanupMedia();
      stopAudio("component-unmount");
    };
  }, []);

  const proactiveWorkKey = session && getFirstMissingTarget(session) ? JSON.stringify([
    session.id, session.estado, restTimer?.sourceExerciseSessionId, restTimer?.startedAtUtc,
    session.ejercicios.map((exercise) => [
      exercise.id, exercise.orden, exercise.omitido, exercise.seriesObjetivo,
      exercise.repeticionesMinimasObjetivo, exercise.repeticionesMaximasObjetivo,
      exercise.rirObjetivoMinimo, exercise.rirObjetivoMaximo, exercise.descansoObjetivoSegundos,
      [...exercise.series].sort((first, second) => first.numeroSerie - second.numeroSerie),
    ]),
  ]) : null;
  if (proactiveEvaluation && proactiveEvaluation.workKey !== proactiveWorkKey) {
    setProactiveEvaluation(null);
  }
  const proactiveSuggestion = proactiveEvaluation?.workKey === proactiveWorkKey
    ? proactiveEvaluation.suggestion
    : null;

  useEffect(() => {
    if (!session?.id || !restTimer?.startedAtUtc || !restTimer.sourceExerciseSessionId) return;
    const source = session.ejercicios.find((exercise) => exercise.id === restTimer.sourceExerciseSessionId);
    if (!source || source.descansoObjetivoSegundos <= 0) return;
    const dueAt = new Date(restTimer.startedAtUtc).getTime()
      + (source.descansoObjetivoSegundos + 60) * 1000;
    const timeout = window.setTimeout(
      () => setProactivePulse((current) => current + 1),
      Math.max(0, dueAt - Date.now()),
    );
    return () => window.clearTimeout(timeout);
  }, [restTimer?.sourceExerciseSessionId, restTimer?.startedAtUtc, session]);

  useEffect(() => {
    if (
      !session?.id ||
      !proactiveWorkKey ||
      state !== "idle" ||
      isTrainingInputDirty ||
      showTextInput ||
      pendingAction ||
      coachResponse?.clarification
    ) {
      return;
    }
    let active = true;
    void evaluateLiveCoachProactiveAction({
      sessionId: session.id,
      snapshot: restTimer?.startedAtUtc && restTimer.sourceExerciseSessionId
        ? {
          restExerciseSessionId: restTimer.sourceExerciseSessionId,
          restStartedAtUtc: restTimer.startedAtUtc,
        }
        : null,
    }).then((result) => {
      if (active && result.status === "success") {
        setProactiveEvaluation(result.data.suggestion
          ? { workKey: proactiveWorkKey, suggestion: result.data.suggestion }
          : null);
      }
    });
    return () => {
      active = false;
    };
  }, [
    coachResponse?.clarification,
    isTrainingInputDirty,
    pendingAction,
    proactivePulse,
    restTimer?.sourceExerciseSessionId,
    restTimer?.startedAtUtc,
    session?.id,
    proactiveWorkKey,
    showTextInput,
    state,
  ]);

  function toggleVoice() {
    const next = !voiceEnabled;
    setVoiceEnabled(next);
    try {
      localStorage.setItem(voicePreferenceKey, String(next));
    } catch {
      // Ignore
    }

    if (!next && audioRef.current) {
      stopAudio("voice-disabled");
      setState("success");
    }
  }

  function getClientSnapshot(): LiveCoachClientSnapshot {
    const authoritativeTarget = session ? getFirstMissingTarget(session) : null;
    const currentExercise = authoritativeTarget?.exercise ?? null;
    const currentSetIndex = authoritativeTarget?.setNumber ?? null;

    const capturedAtUtc = new Date().toISOString();

    return {
      exerciseId: currentExercise?.ejercicioId ?? null,
      restTimer: {
        capturedAtUtc,
        isActive: restTimer?.isActive ?? false,
        remainingSeconds: restTimer?.remainingSeconds ?? 0,
      },
      setIndex: currentSetIndex,
      visibleExerciseSessionId: visibleExerciseSessionId ?? currentExercise?.id ?? null,
    };
  }

  function attachAudioEventListeners(
    audio: HTMLAudioElement,
    listenForPendingConfirmation: boolean,
  ) {
    audio.onplay = () => {
      setState("speaking");
    };
    audio.onplaying = () => {
      setState("speaking");
    };
    audio.onpause = () => {
      if (!audio.ended) setState("success");
    };
    audio.onended = () => {
      audio.currentTime = 0;
      if (listenForPendingConfirmation && dialogRef.current?.open) {
        void startRecording(true);
      } else {
        setState("success");
      }
    };
    audio.onerror = () => {
      stopAudio("audio-error");
      setVoiceError("No se pudo reproducir la voz. Podés leer la respuesta en texto.");
      setState("success");
    };
    audio.onabort = audio.onerror;
  }

  async function playSpokenAnswer(
    responseId: string,
    isUserGesture = false,
    listenForPendingConfirmation = false,
  ) {
    if (audioRef.current && isUserGesture) {
      try {
        audioRef.current.currentTime = 0;
        await audioRef.current.play();
        return;
      } catch {
        stopAudio("play-rejected-reuse");
        setState("success");
        return;
      }
    }

    stopAudio("replace-audio");
    setVoiceError(null);
    const controller = new AbortController();
    speechAbortRef.current = controller;

    try {
      const response = await fetch("/api/coach/live/speech", {
        body: JSON.stringify({ responseId }),
        headers: {
          "Content-Type": "application/json",
        },
        method: "POST",
        signal: controller.signal,
      });

      if (speechAbortRef.current !== controller) return;

      if (!response.ok) {
        const problem = await response.json().catch(() => null) as { code?: string } | null;
        if (speechAbortRef.current !== controller) return;
        const providerMessage = getCoachProviderMessage(response.status, problem?.code);
        speechAbortRef.current = null;
        const message = response.status === 404
          ? "La respuesta de voz expiró. Hacé una nueva consulta."
          : response.status === 401
            ? "Tu sesión venció. Podés leer la respuesta en texto."
            : `${providerMessage ?? "No se pudo generar la voz."} Podés leer la respuesta en texto.`;
        setVoiceError(message);
        setState("success");
        return;
      }

      const blob = await response.blob();
      if (speechAbortRef.current !== controller) return;
      if (blob.size === 0) {
        if (speechAbortRef.current === controller) speechAbortRef.current = null;
        setVoiceError("El servicio de voz devolvió un audio vacío.");
        setState("success");
        return;
      }
      const url = URL.createObjectURL(blob);
      currentAudioUrlRef.current = url;
      speechAbortRef.current = null;

      const audio = new Audio(url);
      attachAudioEventListeners(audio, listenForPendingConfirmation);
      audioRef.current = audio;

      try {
        await audio.play();
      } catch {
        // Autoplay bloqueado por políticas del navegador (pérdida de user activation tras llamadas asíncronas).
        // Mantenemos audioRef y el URL cargados para que el usuario pueda reproducir al pulsar "Escuchar".
        setState("success");
      }
    } catch (error) {
      if (error instanceof DOMException && error.name === "AbortError") return;
      if (speechAbortRef.current === controller) speechAbortRef.current = null;
      setVoiceError("No se pudo conectar con el servicio de voz.");
      setState("success");
    }
  }

  async function askCoach(questionText: string, inputKind: "audio" | "text") {
    if (!session?.id) {
      setErrorMessage("No hay una sesión activa de entrenamiento.");
      setState("error");
      return;
    }

    setProactiveEvaluation(null);
    stopAudio("new-query-ask");
    setActionError(null);
    setRetryIntent({ inputKind, kind: "respond", question: questionText });
    setState("answering");
    const interactionGeneration = ++interactionGenerationRef.current;

    const snapshot = inputKind === "audio"
      ? interactionSnapshotRef.current ?? getClientSnapshot()
      : getClientSnapshot();
    interactionSnapshotRef.current = null;

    const result = await respondLiveCoachAction({
      clientSnapshot: snapshot,
      clientTurnId: crypto.randomUUID(),
      inputKind,
      sessionId: session.id,
      text: questionText,
    });

    if (interactionGeneration !== interactionGenerationRef.current) return;

    if (result.status === "success") {
      const nextPendingAction = result.data.pendingAction ?? null;
      const shouldApplyClientAction = Boolean(
        result.data.clientAction &&
        !appliedClientActionsRef.current.has(result.data.responseId),
      );
      let clientActionApplied = true;
      if (result.data.updatedSession) {
        clientActionApplied = onSessionUpdated?.(
          result.data.updatedSession,
          shouldApplyClientAction ? result.data.clientAction : null,
        ) ?? false;
      } else if (result.data.clientAction && shouldApplyClientAction) {
        clientActionApplied = onClientAction?.(result.data.clientAction) ?? false;
      }
      if (result.data.clientAction && shouldApplyClientAction) {
        if (!clientActionApplied) {
          setErrorMessage("No pude aplicar la acción en Training.");
          setState("error");
          return;
        }
        appliedClientActionsRef.current.add(result.data.responseId);
      }
      setCoachResponse({ ...result.data, pendingAction: null });
      setPendingAction(nextPendingAction);
      setRetryIntent(null);

      if (result.data.canSynthesizeVoice && voiceEnabled) {
        await playSpokenAnswer(
          result.data.responseId,
          false,
          inputKind === "audio" && Boolean(nextPendingAction),
        );
      } else {
        setState("success");
        if (inputKind === "audio" && nextPendingAction) {
          await startRecording(true);
        }
      }
    } else {
      setErrorMessage(result.message ?? "No se pudo obtener la respuesta del Coach.");
      setState("error");
    }
  }

  async function handleTextSubmit(event: FormEvent) {
    event.preventDefault();
    const query = textInput.trim();
    if (!query) return;

    setTranscript(query);
    setTextInput("");
    setShowTextInput(false);
    await askCoach(query, "text");
  }

  async function startRecording(preserveCurrentResponse = false) {
    if (
      actionPending ||
      recordingStartPendingRef.current ||
      recorderRef.current?.state === "recording"
    ) return;
    cleanupMedia();
    const captureGeneration = captureGenerationRef.current;
    const interactionGeneration = ++interactionGenerationRef.current;
    recordingStartPendingRef.current = true;
    interactionSnapshotRef.current = getClientSnapshot();
    stopAudio("new-query-audio");
    setErrorMessage(null);
    setRetryIntent(null);
    setShowTextInput(false);
    if (!preserveCurrentResponse) {
      setTranscript(null);
      setCoachResponse(null);
    }
    setActionError(null);

    if (
      typeof window === "undefined" ||
      !navigator?.mediaDevices?.getUserMedia ||
      typeof MediaRecorder === "undefined"
    ) {
      setErrorMessage("Tu navegador no soporta grabación de audio o requiere conexión segura (HTTPS).");
      setRetryIntent({ kind: "record" });
      recordingStartPendingRef.current = false;
      setState("error");
      return;
    }

    setState("requestingPermission");

    let stream: MediaStream;
    try {
      stream = await navigator.mediaDevices.getUserMedia({
        audio: {
          autoGainControl: true,
          channelCount: 1,
          echoCancellation: true,
          noiseSuppression: true,
        },
      });
    } catch (err: unknown) {
      recordingStartPendingRef.current = false;
      if (captureGeneration !== captureGenerationRef.current) return;
      const isDenied =
        err instanceof DOMException &&
        (err.name === "NotAllowedError" || err.name === "PermissionDeniedError");
      setErrorMessage(
        isDenied
          ? "Permiso de micrófono denegado. Habilitá el acceso al micrófono en la configuración de tu navegador."
          : "No se pudo acceder al micrófono del dispositivo.",
      );
      setRetryIntent({ kind: "record" });
      setState("error");
      return;
    }

    if (captureGeneration !== captureGenerationRef.current || !dialogRef.current?.open) {
      stream.getTracks().forEach((track) => track.stop());
      recordingStartPendingRef.current = false;
      return;
    }

    streamRef.current = stream;
    const mimeType = getBestSupportedMimeType();

    let recorder: MediaRecorder;
    try {
      recorder = mimeType ? new MediaRecorder(stream, { mimeType }) : new MediaRecorder(stream);
    } catch {
      try {
        recorder = new MediaRecorder(stream);
      } catch {
        stream.getTracks().forEach((track) => track.stop());
        streamRef.current = null;
        recordingStartPendingRef.current = false;
        setRetryIntent({ kind: "record" });
        setErrorMessage("No se pudo iniciar la grabación en este dispositivo.");
        setState("error");
        return;
      }
    }

    recorderRef.current = recorder;
    chunksRef.current = [];

    recorder.ondataavailable = (event) => {
      if (event.data && event.data.size > 0) {
        chunksRef.current.push(event.data);
      }
    };

    recorder.onerror = () => {
      cleanupMedia();
      setRetryIntent({ kind: "record" });
      setErrorMessage("La grabación se interrumpió. Intentá nuevamente.");
      setState("error");
    };

    recorder.onstop = async () => {
      const elapsed = Date.now() - startTimeRef.current;
      const finalChunks = [...chunksRef.current];
      cleanupMedia();

      if (finalChunks.length === 0) {
        setRetryIntent({ kind: "record" });
        setErrorMessage("No se grabaron datos de audio.");
        setState("error");
        return;
      }

      const recordedBlob = new Blob(finalChunks, {
        type: recorder.mimeType || mimeType || "audio/webm",
      });

      if (recordedBlob.size < 1024) {
        setRetryIntent({ kind: "record" });
        setErrorMessage("La grabación fue demasiado corta o vacía. Hablá más cerca del micrófono.");
        setState("error");
        return;
      }

      setState("transcribing");

      const formData = new FormData();
      const filename = getAudioFileExtension(recorder.mimeType || mimeType);
      formData.append("audio", recordedBlob, filename);
      formData.append("interactionId", crypto.randomUUID());
      formData.append("clientTurnId", crypto.randomUUID());
      formData.append("mimeType", recorder.mimeType || mimeType || "audio/webm");
      formData.append("durationMilliseconds", Math.round(elapsed).toString());

      const result = await transcribeLiveAudioAction(formData);

      if (interactionGeneration !== interactionGenerationRef.current) return;

      if (result.status === "success") {
        const text = result.data.transcript;
        setTranscript(text);
        await askCoach(text, "audio");
      } else {
        setRetryIntent({ kind: "record" });
        setErrorMessage(result.message || "Ocurrió un error al procesar el audio.");
        setState("error");
      }
    };

    startTimeRef.current = Date.now();
    setCaptureSeconds(0);
    captureClockRef.current = setInterval(() => {
      setCaptureSeconds(Math.floor((Date.now() - startTimeRef.current) / 1000));
    }, 500);

    // Link waveform to real microphone audio via AnalyserNode (degrades cleanly to 0 if unavailable)
    try {
      const AudioCtx = window.AudioContext;
      if (AudioCtx) {
        const audioCtx = new AudioCtx();
        const source = audioCtx.createMediaStreamSource(stream);
        const analyser = audioCtx.createAnalyser();
        analyser.fftSize = 256;
        analyser.smoothingTimeConstant = 0.78;
        source.connect(analyser);
        audioContextRef.current = audioCtx;
        const data = new Uint8Array(analyser.frequencyBinCount);
        let lastFrameAt = 0;
        const sampleLevel = (ts: number) => {
          if (audioContextRef.current !== audioCtx) return;
          if (ts - lastFrameAt >= 50) {
            lastFrameAt = ts;
            analyser.getByteTimeDomainData(data);
            let sumSquares = 0;
            for (let i = 0; i < data.length; i += 1) {
              const centered = (data[i] - 128) / 128;
              sumSquares += centered * centered;
            }
            const rms = Math.sqrt(sumSquares / data.length);
            setAudioLevel(Math.min(1, rms * 3.5));
          }
          rafRef.current = requestAnimationFrame(sampleLevel);
        };
        rafRef.current = requestAnimationFrame(sampleLevel);
      }
    } catch {
      setAudioLevel(0);
    }

    recorder.start();
    recordingStartPendingRef.current = false;
    setState("listening");

    // Auto-stop at 15 seconds
    timerRef.current = setTimeout(() => {
      if (recorderRef.current && recorderRef.current.state === "recording") {
        recorderRef.current.stop();
      }
    }, 15000);
  }

  function cancelCapture() {
    interactionGenerationRef.current += 1;
    cleanupMedia();
    setState(pendingAction || coachResponse ? "success" : "idle");
  }

  function stopRecording() {
    if (timerRef.current) {
      clearTimeout(timerRef.current);
      timerRef.current = null;
    }
    if (recorderRef.current && recorderRef.current.state === "recording") {
      recorderRef.current.stop();
    }
  }

  function handleReset() {
    interactionGenerationRef.current += 1;
    cleanupMedia();
    stopAudio("manual-reset");
    setVoiceError(null);
    setState("idle");
    setTranscript(null);
    setCoachResponse(null);
    setPendingAction(null);
    setErrorMessage(null);
    setTextInput("");
    setActionPending(false);
    setActionError(null);
    setRetryIntent(null);
    setShowTextInput(false);
  }

  function handleCancelOrClose() {
    interactionGenerationRef.current += 1;
    const pendingActionId = pendingAction?.actionId;
    if (pendingActionId) void cancelLiveCoachPendingActionRequest(pendingActionId);
    cleanupMedia();
    stopAudio("sheet-close");
    setVoiceError(null);
    setState("idle");
    setTranscript(null);
    setCoachResponse(null);
    setPendingAction(null);
    setErrorMessage(null);
    setTextInput("");
    setActionPending(false);
    setActionError(null);
    setRetryIntent(null);
    setShowTextInput(false);
    dialogRef.current?.close();
  }

  async function retryLastFailure() {
    const retry = retryIntent;
    if (!retry) {
      handleReset();
      return;
    }
    if (retry.kind === "respond") {
      await askCoach(retry.question, retry.inputKind);
      return;
    }
    await startRecording(Boolean(pendingAction || coachResponse?.clarification));
  }

  function openTextFallbackFromError() {
    cleanupMedia();
    stopAudio("error-text-fallback");
    setErrorMessage(null);
    setRetryIntent(null);
    setShowTextInput(true);
    setState(coachResponse?.clarification ? "success" : "idle");
  }

  async function confirmPendingAction() {
    if (!pendingAction || actionPending) return;

    cleanupMedia();
    stopAudio("confirm-pending-action");
    setActionPending(true);
    setActionError(null);

    const result = await confirmLiveCoachPendingAction(
      pendingAction.actionId,
      restTimer?.isActive === true,
    );
    setActionPending(false);

    if (result.status === "success") {
      onSessionUpdated?.(result.data.updatedSession, result.data.clientAction);
      setTranscript(null);
      setCoachResponse((current) => current ? {
        ...current,
        canSynthesizeVoice: false,
        pendingAction: null,
        text: result.data.text,
      } : current);
      setPendingAction(null);
      setState("success");
      return;
    }

    if (result.status === "conflict" || result.status === "expired" || result.status === "not-found") {
      setCoachResponse((current) => current ? { ...current, pendingAction: null } : current);
      setPendingAction(null);
      setErrorMessage(getInvalidPendingActionMessage(pendingAction.type, result.status));
      setState("error");
      return;
    }

    if (isAdaptationPendingAction(pendingAction.type)) {
      setActionError("No pudimos aplicar el ajuste. Intentá nuevamente.");
      setState("success");
      return;
    }

    setActionError(pendingAction.type === "SkipCurrentExercise"
      ? "No pudimos omitir el ejercicio. Intentá nuevamente."
      : pendingAction.type === "ReactivateExercise"
        ? "No pudimos reactivar el ejercicio. Intentá nuevamente."
      : "No pudimos registrar la serie. Intentá nuevamente.");
    setState("success");
  }

  function cancelPendingAction() {
    const actionId = pendingAction?.actionId;
    if (actionId) void cancelLiveCoachPendingActionRequest(actionId);
    handleReset();
  }

  function openSheet() {
    const dialog = dialogRef.current;
    if (!dialog || dialog.open) return;
    dialog.showModal();
  }

  function handleBackdropClick(event: MouseEvent<HTMLDialogElement>) {
    if (event.target !== event.currentTarget) {
      return;
    }

    const bounds = event.currentTarget.getBoundingClientRect();
    const outside =
      event.clientX < bounds.left ||
      event.clientX > bounds.right ||
      event.clientY < bounds.top ||
      event.clientY > bounds.bottom;

    if (outside) handleCancelOrClose();
  }

  const clarification = pendingAction ? null : coachResponse?.clarification ?? null;
  const showClarification = Boolean(clarification && state === "success");
  const showProactiveSuggestion = Boolean(
    proactiveSuggestion && !pendingAction && !showClarification && state === "idle",
  );
  const visual = mapLiveCoachVisualState(state, pendingAction !== null);
  const isProcessing =
    state === "requestingPermission" || state === "transcribing" || state === "answering";
  const isListening = state === "listening";
  const isSpeaking = state === "speaking";
  const confirmationControlsDisabled = actionPending || isProcessing || isListening;
  const showVoiceConfirmationAction = !isProcessing && !isListening && !isSpeaking;
  const pendingLabels = pendingAction ? pendingActionLabels[pendingAction.type] : null;
  const parsedSetConfirmation = pendingAction ? parsePendingSetSummary(pendingAction) : null;
  const pendingError =
    actionError ?? (state === "error" ? getVisibleErrorMessage(errorMessage) : null);

  const authoritativeTarget = session ? getFirstMissingTarget(session) : null;
  const activeContextExercise =
    session?.ejercicios.find((ex) => ex.id === visibleExerciseSessionId) ??
    authoritativeTarget?.exercise ??
    session?.ejercicios[0] ??
    null;

  const secondaryCircleButtonClass =
    "flex size-11 shrink-0 items-center justify-center rounded-full bg-surface-elevated text-text-secondary transition-colors duration-[var(--motion-instant)] hover:bg-surface-active hover:text-text-primary disabled:opacity-40 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none";

  const bottomVoiceDock = (
    <div className="mt-6 flex flex-col items-center">
      {showTextInput && !isListening && !isProcessing ? (
        <form className="mb-4 w-full" onSubmit={handleTextSubmit}>
          <div className="flex gap-2">
            <input
              aria-label="Pregunta al Live Coach"
              autoFocus
              className="min-h-11 flex-1 rounded-control-sm border border-border bg-surface-elevated px-3.5 text-sm text-text-primary placeholder:text-text-muted focus-visible:outline-2 focus-visible:outline-focus"
              onChange={(event) => setTextInput(event.target.value)}
              placeholder={
                showClarification ? "Escribí tu respuesta" : "Ej: ¿Qué ejercicio sigue?"
              }
              type="text"
              value={textInput}
            />
            <button
              aria-label="Enviar pregunta"
              className="flex size-11 shrink-0 items-center justify-center rounded-control-sm bg-primary text-primary-foreground transition-opacity hover:opacity-90 disabled:opacity-40 focus-visible:outline-2 focus-visible:outline-focus"
              disabled={!textInput.trim()}
              type="submit"
            >
              <ArrowRight aria-hidden="true" size={18} />
            </button>
          </div>
        </form>
      ) : null}

      <div className="flex items-center justify-center gap-5">
        {isListening ? (
          <button
            aria-label="Cancelar captura"
            className={secondaryCircleButtonClass}
            onClick={cancelCapture}
            type="button"
          >
            <X aria-hidden="true" size={18} strokeWidth={2} />
          </button>
        ) : (
          <button
            aria-label={showTextInput ? "Ocultar teclado" : "Escribir al Coach"}
            aria-pressed={showTextInput}
            className={cn(
              secondaryCircleButtonClass,
              showTextInput && "bg-surface-active text-text-primary",
            )}
            disabled={isProcessing}
            onClick={() => setShowTextInput((current) => !current)}
            type="button"
          >
            <Keyboard aria-hidden="true" size={18} strokeWidth={1.85} />
          </button>
        )}

        <VoiceMicButton
          onRetry={() => void retryLastFailure()}
          onStartListening={() => void startRecording(Boolean(coachResponse && showClarification))}
          onStopListening={stopRecording}
          onStopResponding={() => {
            stopAudio("manual-stop");
            setState("success");
          }}
          size="immersive"
          state={visual.micState}
        />

        <button
          aria-label={isImmersive ? "Salir de pantalla completa" : "Expandir Live Coach"}
          aria-pressed={isImmersive}
          className={secondaryCircleButtonClass}
          onClick={() => setIsImmersive((current) => !current)}
          type="button"
        >
          {isImmersive ? (
            <Minimize2 aria-hidden="true" size={17} strokeWidth={1.85} />
          ) : (
            <Maximize2 aria-hidden="true" size={17} strokeWidth={1.85} />
          )}
        </button>
      </div>

      <p className="mt-3 text-[0.8125rem] text-text-muted">{visual.caption}</p>
    </div>
  );

  return (
    <>
      {triggerVariant === "dock" ? (
        <div className="mt-auto pt-3">
          <button
            aria-controls="live-coach-dialog"
            aria-haspopup="dialog"
            aria-label={`Abrir Live Coach. Estado: ${visual.dockStatusLabel}`}
            className="group flex min-h-[4.25rem] w-full items-center justify-between gap-3 rounded-container bg-surface px-4 py-2.5 text-left transition-colors hover:bg-surface-elevated/80 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus"
            onClick={openSheet}
            type="button"
          >
            <span className="flex min-w-0 items-center gap-3">
              <span className="relative shrink-0">
                <CoachEyes
                  ambientMotion={false}
                  expression={visual.eyesExpression}
                  operationalState={visual.eyesOperationalState}
                  size={32}
                />
                {proactiveSuggestion ? (
                  <span
                    aria-label="Live Coach tiene una sugerencia"
                    className="absolute -right-1 -top-1 size-2 rounded-full bg-thermal-accent"
                  />
                ) : null}
              </span>
              <span className="min-w-0">
                <span className="block font-brand text-[0.9375rem] font-bold leading-5 text-text-primary">
                  Coach
                </span>
                <span className="block truncate text-[0.8125rem] leading-4 text-text-secondary">
                  {proactiveSuggestion ? "Tiene una sugerencia para tu sesión" : "Tocá para hablar"}
                </span>
              </span>
            </span>

            <span
              aria-hidden="true"
              className="flex size-12 shrink-0 items-center justify-center rounded-full bg-primary text-primary-foreground transition-transform duration-[var(--motion-instant)] group-hover:bg-primary-pressed group-active:scale-[0.96] motion-reduce:transition-none"
            >
              <Mic size={20} strokeWidth={2} />
            </span>
          </button>
        </div>
      ) : (
        <button
          aria-controls="live-coach-dialog"
          aria-haspopup="dialog"
          aria-label={`Abrir Live Coach. Estado: ${visual.dockStatusLabel}`}
          className="relative flex min-h-12 shrink-0 items-center gap-2 rounded-control-sm px-2 text-text-secondary transition-colors duration-150 hover:bg-surface-active hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus motion-reduce:transition-none"
          onClick={openSheet}
          type="button"
        >
          <CoachEyes
            ambientMotion={false}
            expression={visual.eyesExpression}
            operationalState={visual.eyesOperationalState}
            size={28}
          />
          <span className="hidden text-[0.8125rem] font-semibold min-[380px]:inline">
            Live Coach
          </span>
          {proactiveSuggestion ? (
            <span
              aria-label="Live Coach tiene una sugerencia"
              className="absolute right-1 top-1 size-2 rounded-full bg-thermal-accent"
            />
          ) : null}
        </button>
      )}

      <dialog
        aria-labelledby="live-coach-prototype-title"
        aria-modal="true"
        className={cn(
          "fixed inset-x-0 bottom-0 m-0 w-full max-w-none overflow-y-auto text-text-primary shadow-elevated backdrop:bg-black/45",
          isImmersive
            ? "top-0 h-dvh max-h-dvh rounded-none border-0 bg-background"
            : "top-auto max-h-[76dvh] rounded-t-container border-t border-border/80 bg-surface sm:inset-x-auto sm:left-1/2 sm:max-w-[26rem] sm:-translate-x-1/2 sm:rounded-t-container",
        )}
        id="live-coach-dialog"
        onCancel={(event) => {
          event.preventDefault();
          handleCancelOrClose();
        }}
        onClick={handleBackdropClick}
        ref={dialogRef}
      >
        {!isImmersive ? (
          <div className="mx-auto mt-2.5 h-1 w-9 rounded-full bg-border-strong/75" />
        ) : null}

        <div
          className={cn(
            "mx-auto flex w-full max-w-[26rem] flex-col px-5 pb-[calc(1.5rem+env(safe-area-inset-bottom))] pt-3",
            isImmersive && "min-h-dvh justify-between pt-[max(1rem,env(safe-area-inset-top))]",
          )}
        >
          {/* Compact header: Live Coach title + voice preference + immersive toggle + close */}
          <div>
            <header className="flex items-center justify-between gap-2">
              <h2
                className="font-brand text-[0.9375rem] font-semibold leading-5 text-text-secondary"
                id="live-coach-prototype-title"
              >
                Live Coach
              </h2>

              <div className="flex items-center gap-0.5">
                <button
                  aria-label={
                    voiceEnabled ? "Desactivar respuestas por voz" : "Activar respuestas por voz"
                  }
                  aria-pressed={voiceEnabled}
                  className={cn(
                    "flex size-10 shrink-0 items-center justify-center rounded-control-sm transition-colors focus-visible:outline-2 focus-visible:outline-focus",
                    voiceEnabled
                      ? "text-text-secondary hover:bg-surface-elevated hover:text-text-primary"
                      : "text-text-muted hover:bg-surface-elevated hover:text-text-secondary",
                  )}
                  onClick={toggleVoice}
                  title={voiceEnabled ? "Voz activada" : "Voz desactivada"}
                  type="button"
                >
                  {voiceEnabled ? (
                    <Volume2 aria-hidden="true" size={18} strokeWidth={1.85} />
                  ) : (
                    <VolumeX aria-hidden="true" size={18} strokeWidth={1.85} />
                  )}
                </button>

                <button
                  aria-label={isImmersive ? "Modo compacto" : "Modo inmersivo"}
                  aria-pressed={isImmersive}
                  className="flex size-10 shrink-0 items-center justify-center rounded-control-sm text-text-secondary transition-colors hover:bg-surface-elevated hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus"
                  onClick={() => setIsImmersive((current) => !current)}
                  type="button"
                >
                  {isImmersive ? (
                    <Minimize2 aria-hidden="true" size={16} strokeWidth={1.85} />
                  ) : (
                    <Maximize2 aria-hidden="true" size={16} strokeWidth={1.85} />
                  )}
                </button>

                <button
                  aria-label="Cerrar Live Coach"
                  className="flex size-10 shrink-0 items-center justify-center rounded-control-sm text-text-secondary transition-colors hover:bg-surface-elevated hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus"
                  onClick={handleCancelOrClose}
                  type="button"
                >
                  <X aria-hidden="true" size={18} strokeWidth={1.85} />
                </button>
              </div>
            </header>

            {/* In immersive fullscreen, keep active exercise & live rest countdown visible */}
            {isImmersive && (activeContextExercise || restTimer?.isActive) ? (
              <div className="mt-3 flex flex-wrap items-center justify-between gap-2 rounded-control-sm bg-surface px-3.5 py-2 text-[0.8125rem] tabular-nums">
                <span className="min-w-0 truncate font-medium text-text-primary">
                  {activeContextExercise?.nombre ?? "Entrenamiento en curso"}
                  {authoritativeTarget
                    ? ` · Serie ${authoritativeTarget.setNumber}/${authoritativeTarget.exercise.seriesObjetivo}`
                    : ""}
                </span>
                {restTimer?.isActive && restTimer.remainingSeconds != null ? (
                  <span className="shrink-0 font-brand font-semibold text-thermal-accent">
                    Descanso · {formatRestClock(restTimer.remainingSeconds)}
                  </span>
                ) : null}
              </div>
            ) : null}
          </div>

          {/* Central focal stage */}
          <div className={cn(styles.stateBody, "flex flex-1 flex-col justify-center py-4")} key={`${state}-${pendingAction?.actionId ?? "none"}`}>
            <section
              aria-atomic="true"
              aria-busy={isProcessing}
              aria-live="polite"
              className="flex flex-col items-center text-center"
            >
              <CoachEyes
                ambientMotion
                expression={visual.eyesExpression}
                operationalState={visual.eyesOperationalState}
                size={76}
              />

              {/* CONFIRMATION STATE */}
              {pendingAction ? (
                <div className="mt-4 w-full">
                  {pendingAction.adaptationPreview ? (
                    <div className="text-left">
                      <LiveAdaptationPreviewContent
                        key={pendingAction.actionId}
                        preview={pendingAction.adaptationPreview}
                      />
                    </div>
                  ) : parsedSetConfirmation ? (
                    <>
                      <h3 className="font-brand text-[1.125rem] font-bold leading-6 text-text-primary">
                        {parsedSetConfirmation.title}
                      </h3>
                      <p className="mt-1 text-[0.875rem] text-text-secondary">
                        {parsedSetConfirmation.subtitle}
                      </p>
                      <dl className="mt-5 grid grid-cols-3 gap-2 text-center tabular-nums">
                        <div>
                          <dd className="font-brand text-[1.5rem] font-bold leading-none text-text-primary">
                            {parsedSetConfirmation.weight ?? "—"}
                          </dd>
                          <dt className="mt-1 text-[0.75rem] text-text-muted">kg</dt>
                        </div>
                        <div>
                          <dd className="font-brand text-[1.5rem] font-bold leading-none text-text-primary">
                            {parsedSetConfirmation.reps ?? "—"}
                          </dd>
                          <dt className="mt-1 text-[0.75rem] text-text-muted">reps</dt>
                        </div>
                        <div>
                          <dd className="font-brand text-[1.5rem] font-bold leading-none text-text-primary">
                            {parsedSetConfirmation.rir ?? "—"}
                          </dd>
                          <dt className="mt-1 text-[0.75rem] text-text-muted">RIR</dt>
                        </div>
                      </dl>
                    </>
                  ) : (
                    <>
                      <h3 className="font-brand text-[1.125rem] font-bold leading-6 text-text-primary">
                        {pendingAction.summary.split(" · ")[0]}
                      </h3>
                      {pendingAction.summary.includes(" · ") ? (
                        <p className="mt-1 text-[0.875rem] text-text-secondary">
                          {pendingAction.summary.split(" · ").slice(1).join(" · ")}
                        </p>
                      ) : null}
                    </>
                  )}

                  {isListening ? (
                    <div className="mt-4 flex flex-col items-center">
                      <p className="text-[0.875rem] font-semibold text-thermal-accent">Escuchando</p>
                      <AudioWaveform
                        className="mt-2.5"
                        density="default"
                        level={audioLevel}
                        variant="listening"
                      />
                      <p className="mt-1.5 text-[0.75rem] text-text-muted tabular-nums">
                        {formatCaptureClock(captureSeconds)}
                      </p>
                    </div>
                  ) : null}

                  {pendingError ? (
                    <p className="mt-3 text-sm leading-5 text-error" role="alert">
                      {pendingError}
                    </p>
                  ) : null}

                  {voiceError ? (
                    <p className="mt-2 text-[0.8125rem] leading-5 text-warning" role="status">
                      {voiceError}
                    </p>
                  ) : null}

                  <div className="mt-6 space-y-3">
                    {isListening ? (
                      <Button fullWidth onClick={stopRecording} size="lg" variant="primary">
                        <Square aria-hidden="true" className="fill-current" size={14} />
                        <span>Detener y enviar</span>
                      </Button>
                    ) : (
                      <Button
                        disabled={confirmationControlsDisabled}
                        fullWidth
                        isLoading={actionPending}
                        onClick={() => void confirmPendingAction()}
                        size="lg"
                        variant="primary"
                      >
                        {pendingLabels?.confirm ?? "Confirmar"}
                      </Button>
                    )}

                    <div className="flex flex-wrap items-center justify-center gap-x-5 gap-y-1">
                      <button
                        className="inline-flex min-h-10 items-center rounded-control-sm px-2 text-[0.875rem] font-medium text-text-secondary transition-colors hover:text-text-primary disabled:opacity-40 focus-visible:outline-2 focus-visible:outline-focus"
                        disabled={actionPending || isProcessing}
                        onClick={cancelPendingAction}
                        type="button"
                      >
                        {pendingLabels?.cancel ?? "Cancelar"}
                      </button>

                      {showVoiceConfirmationAction ? (
                        <button
                          className="inline-flex min-h-10 items-center gap-1.5 rounded-control-sm px-2 text-[0.875rem] font-medium text-text-secondary transition-colors hover:text-text-primary disabled:opacity-40 focus-visible:outline-2 focus-visible:outline-focus"
                          disabled={actionPending}
                          onClick={() => void startRecording(true)}
                          type="button"
                        >
                          <Mic aria-hidden="true" size={14} strokeWidth={1.9} />
                          <span>Responder por voz</span>
                        </button>
                      ) : null}
                    </div>
                  </div>
                </div>
              ) : isListening ? (
                /* LISTENING STATE */
                <div className="mt-4 flex flex-col items-center">
                  <p className="font-brand text-[1rem] font-semibold text-thermal-accent">
                    Escuchando
                  </p>
                  <AudioWaveform
                    className="mt-4"
                    density="default"
                    level={audioLevel}
                    variant="listening"
                  />
                  <p className="mt-3 text-[0.8125rem] text-text-muted tabular-nums">
                    {formatCaptureClock(captureSeconds)}
                  </p>
                </div>
              ) : isProcessing ? (
                /* PROCESSING STATE */
                <p className="mt-5 text-[0.9375rem] font-medium text-text-secondary">
                  Procesando tu consulta
                </p>
              ) : (isSpeaking || state === "success") && coachResponse ? (
                /* RESPONSE / SPEAKING STATE */
                <div className="mt-4 w-full">
                  {coachResponse.isStaleContext ? (
                    <p className="mb-1.5 text-[0.75rem] font-medium text-warning">
                      Contexto actualizado
                    </p>
                  ) : null}

                  <p className="max-h-[min(12rem,32dvh)] overflow-y-auto font-brand text-[1rem] font-semibold leading-6 text-text-primary activity-scrollbar">
                    {coachResponse.text}
                  </p>

                  {transcript ? (
                    <p className="mt-2 truncate text-[0.8125rem] text-text-muted">
                      &ldquo;{transcript}&rdquo;
                    </p>
                  ) : null}

                  {voiceError ? (
                    <p className="mt-2 text-[0.8125rem] leading-5 text-warning" role="status">
                      {voiceError}
                    </p>
                  ) : null}

                  {isSpeaking ? (
                    <div className="mt-3 flex flex-col items-center gap-2">
                      <AudioWaveform density="compact" level={0.55} variant="responding" />
                      <button
                        className="inline-flex min-h-9 items-center gap-1.5 rounded-control-sm px-2.5 text-[0.8125rem] font-medium text-text-secondary hover:text-text-primary"
                        onClick={() => {
                          stopAudio("manual-stop");
                          setState("success");
                        }}
                        type="button"
                      >
                        <Square aria-hidden="true" className="fill-current" size={11} />
                        <span>Detener audio</span>
                      </button>
                    </div>
                  ) : coachResponse.canSynthesizeVoice ? (
                    <button
                      className="mt-3 inline-flex min-h-9 items-center gap-1.5 rounded-control-sm px-2.5 text-[0.8125rem] font-medium text-text-secondary transition-colors hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus"
                      onClick={() => playSpokenAnswer(coachResponse.responseId, true)}
                      type="button"
                    >
                      <Volume2 aria-hidden="true" size={15} strokeWidth={1.85} />
                      <span>Reproducir respuesta</span>
                    </button>
                  ) : null}

                  {showClarification && clarification ? (
                    <div
                      aria-label="Opciones para responder al Coach"
                      className="mt-4 grid grid-cols-3 gap-2"
                    >
                      {clarification.options.map((option) => (
                        <button
                          className="min-h-11 rounded-control-sm border border-border-strong bg-surface-elevated px-2.5 py-2 text-sm font-semibold text-text-primary transition-colors hover:border-thermal-accent/60 hover:bg-surface-active focus-visible:outline-2 focus-visible:outline-focus"
                          key={option.value}
                          onClick={() => void askCoach(option.value, "text")}
                          type="button"
                        >
                          {option.label}
                        </button>
                      ))}
                    </div>
                  ) : null}
                </div>
              ) : state === "error" ? (
                /* ERROR STATE */
                <div className="mt-4 space-y-3">
                  <p
                    className="flex items-start justify-center gap-2 text-sm leading-5 text-text-secondary"
                    role="alert"
                  >
                    <AlertCircle
                      aria-hidden="true"
                      className="mt-0.5 shrink-0 text-error"
                      size={16}
                    />
                    <span>{getVisibleErrorMessage(errorMessage)}</span>
                  </p>
                  <div className="flex justify-center gap-2">
                    <Button
                      onClick={() => void retryLastFailure()}
                      size="sm"
                      variant="secondary"
                    >
                      <RotateCcw aria-hidden="true" size={14} />
                      <span>{retryIntent ? "Reintentar" : "Volver"}</span>
                    </Button>
                    <Button onClick={openTextFallbackFromError} size="sm" variant="ghost">
                      Escribir
                    </Button>
                  </div>
                </div>
              ) : showProactiveSuggestion && proactiveSuggestion ? (
                /* PROACTIVE SUGGESTION STATE */
                <div className="mt-4 w-full space-y-3" role="status">
                  <p className="font-brand text-[1rem] font-semibold leading-6 text-text-primary">
                    {proactiveSuggestion.text}
                  </p>
                  <div className="flex flex-wrap items-center justify-center gap-2">
                    {proactiveSuggestion.actionLabel && proactiveSuggestion.actionPrompt ? (
                      <Button
                        onClick={() => {
                          const prompt = proactiveSuggestion.actionPrompt;
                          if (!prompt) return;
                          setProactiveEvaluation(null);
                          void askCoach(prompt, "text");
                        }}
                        size="sm"
                        variant="secondary"
                      >
                        {proactiveSuggestion.actionLabel}
                      </Button>
                    ) : null}
                    <Button
                      onClick={() => setProactiveEvaluation(null)}
                      size="sm"
                      variant="ghost"
                    >
                      Ahora no
                    </Button>
                  </div>
                </div>
              ) : (
                /* AVAILABLE / IDLE STATE */
                <div className="mt-4">
                  <h3 className="font-brand text-[1.125rem] font-bold leading-6 text-text-primary">
                    ¿En qué te ayudo?
                  </h3>
                  <p className="mt-1 text-[0.875rem] text-text-secondary">
                    Tocá para hablar
                  </p>
                </div>
              )}
            </section>
          </div>

          {/* Bottom circular mic dock (hidden during confirmation where primary CTA owns bottom) */}
          {!pendingAction ? bottomVoiceDock : null}
        </div>
      </dialog>
    </>
  );
}
