"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import {
  GLOBAL_VOICE_CLIENT_MAX_DURATION_MS,
  GLOBAL_VOICE_MAX_AUDIO_BYTES,
  GLOBAL_VOICE_MIN_AUDIO_BYTES,
  type GlobalVoiceCaptureIntent,
  type GlobalVoiceError,
} from "../types/global-coach-voice.types";
import { createClientVoiceError } from "../utils/global-coach-voice-errors";
import {
  isBackendCompatibleAudioMime,
  selectSupportedRecorderMimeType,
} from "../utils/global-coach-voice-formats";

export type CapturedAudioPayload = {
  blob: Blob;
  mimeType: string;
  durationMs: number;
  intent: GlobalVoiceCaptureIntent;
  durationLimitReached: boolean;
};

export type UseGlobalVoiceCaptureOptions = {
  onCaptured: (payload: CapturedAudioPayload) => void;
  onError: (error: GlobalVoiceError) => void;
  onCanceled?: () => void;
};

export type UseGlobalVoiceCaptureResult = {
  isSupported: boolean;
  isCapturing: boolean;
  elapsedMs: number;
  audioLevel: number;
  startCapture: () => Promise<{ ok: true } | { ok: false; error: GlobalVoiceError }>;
  stopCapture: (intent: GlobalVoiceCaptureIntent) => void;
  cancelCapture: () => void;
  cleanup: () => void;
};

function checkBrowserSupport(): boolean {
  if (typeof window === "undefined") return false;
  if (!window.isSecureContext) return false;
  if (!navigator.mediaDevices || typeof navigator.mediaDevices.getUserMedia !== "function") {
    return false;
  }
  if (typeof MediaRecorder === "undefined") return false;
  return true;
}

function mapPermissionError(err: unknown): GlobalVoiceError {
  if (err && typeof err === "object" && "name" in err) {
    const name = String((err as { name: unknown }).name);
    if (name === "NotAllowedError" || name === "PermissionDeniedError" || name === "SecurityError") {
      return createClientVoiceError("MicPermissionDenied", "permission");
    }
    if (name === "NotFoundError" || name === "DevicesNotFoundError" || name === "OverconstrainedError") {
      return createClientVoiceError("MicUnavailable", "permission");
    }
  }
  return createClientVoiceError("CaptureFailed", "capture");
}

function stopMediaStream(stream: MediaStream | null): void {
  if (!stream) return;
  for (const track of stream.getTracks()) {
    try {
      track.stop();
    } catch {
      // Ignore already-stopped track errors
    }
  }
}

export function useGlobalVoiceCapture(
  options: UseGlobalVoiceCaptureOptions,
): UseGlobalVoiceCaptureResult {
  const [isCapturing, setIsCapturing] = useState(false);
  const [elapsedMs, setElapsedMs] = useState(0);
  const [audioLevel, setAudioLevel] = useState(0);

  const onCapturedRef = useRef(options.onCaptured);
  const onErrorRef = useRef(options.onError);
  const onCanceledRef = useRef(options.onCanceled);

  useEffect(() => {
    onCapturedRef.current = options.onCaptured;
    onErrorRef.current = options.onError;
    onCanceledRef.current = options.onCanceled;
  }, [options.onCaptured, options.onError, options.onCanceled]);

  const sessionIdRef = useRef(0);
  const streamRef = useRef<MediaStream | null>(null);
  const recorderRef = useRef<MediaRecorder | null>(null);
  const audioContextRef = useRef<AudioContext | null>(null);
  const analyserRef = useRef<AnalyserNode | null>(null);
  const rafIdRef = useRef<number | null>(null);
  const durationTimerRef = useRef<ReturnType<typeof setInterval> | null>(null);
  const maxDurationTimeoutRef = useRef<ReturnType<typeof setTimeout> | null>(null);
  const chunksRef = useRef<Blob[]>([]);
  const totalBytesRef = useRef(0);
  const startedAtMsRef = useRef<number | null>(null);
  const pendingIntentRef = useRef<GlobalVoiceCaptureIntent>("send");
  const durationLimitReachedRef = useRef(false);
  const stoppingRef = useRef(false);
  const canceledRef = useRef(false);
  const sizeExceededRef = useRef(false);

  const releaseResources = useCallback(() => {
    if (rafIdRef.current !== null) {
      cancelAnimationFrame(rafIdRef.current);
      rafIdRef.current = null;
    }
    if (durationTimerRef.current !== null) {
      clearInterval(durationTimerRef.current);
      durationTimerRef.current = null;
    }
    if (maxDurationTimeoutRef.current !== null) {
      clearTimeout(maxDurationTimeoutRef.current);
      maxDurationTimeoutRef.current = null;
    }
    analyserRef.current = null;
    if (audioContextRef.current) {
      const ctx = audioContextRef.current;
      audioContextRef.current = null;
      void ctx.close().catch(() => {});
    }
    stopMediaStream(streamRef.current);
    streamRef.current = null;
    recorderRef.current = null;
    setIsCapturing(false);
    setAudioLevel(0);
  }, []);

  const cleanup = useCallback(() => {
    sessionIdRef.current += 1;
    canceledRef.current = true;
    stoppingRef.current = false;
    chunksRef.current = [];
    totalBytesRef.current = 0;
    startedAtMsRef.current = null;

    const recorder = recorderRef.current;
    if (recorder && recorder.state !== "inactive") {
      try {
        recorder.ondataavailable = null;
        recorder.onstop = null;
        recorder.onerror = null;
        recorder.stop();
      } catch {
        // Ignore recorder teardown errors
      }
    }
    releaseResources();
    setElapsedMs(0);
  }, [releaseResources]);

  const stopCaptureInternal = useCallback(
    (intent: GlobalVoiceCaptureIntent, limitReached: boolean) => {
      const recorder = recorderRef.current;
      if (!recorder || stoppingRef.current || recorder.state === "inactive") return;

      stoppingRef.current = true;
      pendingIntentRef.current = intent;
      durationLimitReachedRef.current = limitReached;

      try {
        recorder.stop();
      } catch {
        releaseResources();
        onErrorRef.current(createClientVoiceError("CaptureFailed", "capture"));
      }
    },
    [releaseResources],
  );

  const stopCapture = useCallback(
    (intent: GlobalVoiceCaptureIntent) => {
      stopCaptureInternal(intent, false);
    },
    [stopCaptureInternal],
  );

  const cancelCapture = useCallback(() => {
    const hadActive = Boolean(recorderRef.current || streamRef.current);
    cleanup();
    if (hadActive) {
      onCanceledRef.current?.();
    }
  }, [cleanup]);

  const startCapture = useCallback(async (): Promise<
    { ok: true } | { ok: false; error: GlobalVoiceError }
  > => {
    if (!checkBrowserSupport()) {
      const error = createClientVoiceError("BrowserUnsupported", "capture");
      return { ok: false, error };
    }

    // Ensure any previous session is cleanly disposed before requesting a new stream.
    cleanup();
    const currentSession = ++sessionIdRef.current;
    canceledRef.current = false;
    stoppingRef.current = false;
    sizeExceededRef.current = false;
    durationLimitReachedRef.current = false;
    pendingIntentRef.current = "send";
    chunksRef.current = [];
    totalBytesRef.current = 0;

    let stream: MediaStream;
    try {
      stream = await navigator.mediaDevices.getUserMedia({ audio: true });
    } catch (err) {
      if (sessionIdRef.current !== currentSession) {
        return { ok: false, error: createClientVoiceError("Canceled", "capture") };
      }
      return { ok: false, error: mapPermissionError(err) };
    }

    // Critical guard: if canceled or unmounted while waiting for permission, stop tracks immediately.
    if (sessionIdRef.current !== currentSession || canceledRef.current) {
      stopMediaStream(stream);
      return { ok: false, error: createClientVoiceError("Canceled", "capture") };
    }

    streamRef.current = stream;

    const preferredMime = selectSupportedRecorderMimeType(
      typeof MediaRecorder.isTypeSupported === "function"
        ? (mime) => MediaRecorder.isTypeSupported(mime)
        : undefined,
    );

    let recorder: MediaRecorder;
    try {
      recorder = preferredMime
        ? new MediaRecorder(stream, { mimeType: preferredMime })
        : new MediaRecorder(stream);
    } catch {
      try {
        recorder = new MediaRecorder(stream);
      } catch {
        releaseResources();
        return { ok: false, error: createClientVoiceError("UnsupportedAudio", "capture") };
      }
    }

    recorderRef.current = recorder;

    // Optional real acoustic level metering via AudioContext/AnalyserNode.
    // Failure to create AudioContext must NOT block valid recording.
    try {
      const AudioCtx =
        window.AudioContext ||
        (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext;
      if (AudioCtx) {
        const audioCtx = new AudioCtx();
        const source = audioCtx.createMediaStreamSource(stream);
        const analyser = audioCtx.createAnalyser();
        analyser.fftSize = 256;
        source.connect(analyser);
        audioContextRef.current = audioCtx;
        analyserRef.current = analyser;

        const dataArray = new Uint8Array(analyser.frequencyBinCount);
        let lastUiUpdateMs = 0;
        const sampleLevel = (frameNow: number) => {
          if (sessionIdRef.current !== currentSession || !analyserRef.current) return;
          if (frameNow - lastUiUpdateMs >= 60) {
            analyserRef.current.getByteTimeDomainData(dataArray);
            let sumSquares = 0;
            for (let i = 0; i < dataArray.length; i += 1) {
              const centered = (dataArray[i] - 128) / 128;
              sumSquares += centered * centered;
            }
            const rms = Math.sqrt(sumSquares / dataArray.length);
            const normalized = Math.min(1, Math.max(0, rms * 2.4));
            setAudioLevel(normalized);
            lastUiUpdateMs = frameNow;
          }
          rafIdRef.current = requestAnimationFrame(sampleLevel);
        };
        rafIdRef.current = requestAnimationFrame(sampleLevel);
      }
    } catch {
      // Continue recording cleanly without live waveform metering
    }

    recorder.ondataavailable = (event: BlobEvent) => {
      if (sessionIdRef.current !== currentSession || canceledRef.current) return;
      if (!event.data || event.data.size === 0) return;

      chunksRef.current.push(event.data);
      totalBytesRef.current += event.data.size;

      if (totalBytesRef.current > GLOBAL_VOICE_MAX_AUDIO_BYTES && !sizeExceededRef.current) {
        sizeExceededRef.current = true;
        stoppingRef.current = true;
        try {
          if (recorder.state !== "inactive") recorder.stop();
        } catch {
          // handled in cleanup
        }
      }
    };

    recorder.onerror = () => {
      if (sessionIdRef.current !== currentSession || canceledRef.current) return;
      chunksRef.current = [];
      totalBytesRef.current = 0;
      releaseResources();
      onErrorRef.current(createClientVoiceError("CaptureFailed", "capture"));
    };

    recorder.onstop = () => {
      if (sessionIdRef.current !== currentSession || canceledRef.current) {
        chunksRef.current = [];
        totalBytesRef.current = 0;
        releaseResources();
        return;
      }

      const capturedChunks = chunksRef.current;
      const exceededSize = sizeExceededRef.current;
      const startedAt = startedAtMsRef.current;
      const durationMs = startedAt !== null ? Math.max(0, performance.now() - startedAt) : 0;
      const effectiveMime =
        recorder.mimeType || capturedChunks[0]?.type || preferredMime || "audio/webm";
      const intent = durationLimitReachedRef.current ? "review" : pendingIntentRef.current;
      const limitReached = durationLimitReachedRef.current;

      chunksRef.current = [];
      totalBytesRef.current = 0;
      releaseResources();

      if (exceededSize) {
        onErrorRef.current(createClientVoiceError("AudioPayloadTooLarge", "capture"));
        return;
      }

      const blob = new Blob(capturedChunks, { type: effectiveMime });
      if (blob.size < GLOBAL_VOICE_MIN_AUDIO_BYTES) {
        onErrorRef.current(createClientVoiceError("EmptyAudio", "capture"));
        return;
      }

      if (blob.size > GLOBAL_VOICE_MAX_AUDIO_BYTES) {
        onErrorRef.current(createClientVoiceError("AudioPayloadTooLarge", "capture"));
        return;
      }

      if (!isBackendCompatibleAudioMime(blob.type || effectiveMime)) {
        onErrorRef.current(createClientVoiceError("UnsupportedAudio", "capture"));
        return;
      }

      onCapturedRef.current({
        blob,
        mimeType: blob.type || effectiveMime,
        durationMs,
        intent,
        durationLimitReached: limitReached,
      });
    };

    try {
      startedAtMsRef.current = performance.now();
      setElapsedMs(0);
      setIsCapturing(true);
      // Emit periodic chunks (250ms) to allow bounded size checks during capture
      recorder.start(250);
    } catch {
      releaseResources();
      return { ok: false, error: createClientVoiceError("CaptureFailed", "capture") };
    }

    durationTimerRef.current = setInterval(() => {
      if (sessionIdRef.current !== currentSession || startedAtMsRef.current === null) return;
      setElapsedMs(Math.min(GLOBAL_VOICE_CLIENT_MAX_DURATION_MS, performance.now() - startedAtMsRef.current));
    }, 100);

    // Automatic 30s cutoff: stop capture, release mic, transcribe, and force transcript_review.
    maxDurationTimeoutRef.current = setTimeout(() => {
      if (sessionIdRef.current !== currentSession) return;
      stopCaptureInternal("review", true);
    }, GLOBAL_VOICE_CLIENT_MAX_DURATION_MS);

    return { ok: true };
  }, [cleanup, releaseResources, stopCaptureInternal]);

  // Conservative background privacy: stop active recording if page is hidden or unloaded.
  useEffect(() => {
    const handleVisibilityChange = () => {
      if (document.visibilityState === "hidden" && recorderRef.current) {
        cancelCapture();
      }
    };
    const handlePageHide = () => {
      if (recorderRef.current || streamRef.current) {
        cleanup();
      }
    };

    document.addEventListener("visibilitychange", handleVisibilityChange);
    window.addEventListener("pagehide", handlePageHide);
    return () => {
      document.removeEventListener("visibilitychange", handleVisibilityChange);
      window.removeEventListener("pagehide", handlePageHide);
      cleanup();
    };
  }, [cancelCapture, cleanup]);

  return {
    isSupported: checkBrowserSupport(),
    isCapturing,
    elapsedMs,
    audioLevel,
    startCapture,
    stopCapture,
    cancelCapture,
    cleanup,
  };
}
