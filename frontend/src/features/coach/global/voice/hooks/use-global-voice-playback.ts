"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import type { GlobalVoiceError } from "../types/global-coach-voice.types";
import { createClientVoiceError } from "../utils/global-coach-voice-errors";

export type PlayAudioResult =
  | { status: "playing" }
  | { status: "blocked"; error: GlobalVoiceError }
  | { status: "failed"; error: GlobalVoiceError }
  | { status: "canceled" };

export type UseGlobalVoicePlaybackOptions = {
  onPlaybackStarted?: () => void;
  onPlaybackEnded?: () => void;
  onPlaybackError?: (error: GlobalVoiceError) => void;
};

export type UseGlobalVoicePlaybackResult = {
  isPlaying: boolean;
  hasCachedAudio: boolean;
  playBlob: (blob: Blob) => Promise<PlayAudioResult>;
  replayCachedAudio: () => Promise<PlayAudioResult>;
  stopPlayback: () => void;
  clearCachedAudio: () => void;
};

function isAutoplayBlockedError(err: unknown): boolean {
  if (!err || typeof err !== "object" || !("name" in err)) return false;
  return String((err as { name: unknown }).name) === "NotAllowedError";
}

function isAbortError(err: unknown): boolean {
  if (!err || typeof err !== "object" || !("name" in err)) return false;
  return String((err as { name: unknown }).name) === "AbortError";
}

export function useGlobalVoicePlayback(
  options: UseGlobalVoicePlaybackOptions = {},
): UseGlobalVoicePlaybackResult {
  const [isPlaying, setIsPlaying] = useState(false);
  const [hasCachedAudio, setHasCachedAudio] = useState(false);

  const onStartedRef = useRef(options.onPlaybackStarted);
  const onEndedRef = useRef(options.onPlaybackEnded);
  const onErrorRef = useRef(options.onPlaybackError);

  useEffect(() => {
    onStartedRef.current = options.onPlaybackStarted;
    onEndedRef.current = options.onPlaybackEnded;
    onErrorRef.current = options.onPlaybackError;
  }, [options.onPlaybackStarted, options.onPlaybackEnded, options.onPlaybackError]);

  const playbackEpochRef = useRef(0);
  const audioRef = useRef<HTMLAudioElement | null>(null);
  const objectUrlRef = useRef<string | null>(null);
  const cachedBlobRef = useRef<Blob | null>(null);

  const detachAudioElement = useCallback((revokeUrl: boolean) => {
    const audio = audioRef.current;
    if (audio) {
      audio.onplaying = null;
      audio.onended = null;
      audio.onerror = null;
      try {
        audio.pause();
        audio.currentTime = 0;
        audio.removeAttribute("src");
        audio.load();
      } catch {
        // Ignore teardown errors
      }
      audioRef.current = null;
    }
    if (revokeUrl && objectUrlRef.current) {
      URL.revokeObjectURL(objectUrlRef.current);
      objectUrlRef.current = null;
    }
    setIsPlaying(false);
  }, []);

  const stopPlayback = useCallback(() => {
    playbackEpochRef.current += 1;
    // Keep cachedBlobRef intact so user can replay without re-calling ElevenLabs;
    // revoke active ObjectURL until next play/replay.
    detachAudioElement(true);
  }, [detachAudioElement]);

  const clearCachedAudio = useCallback(() => {
    playbackEpochRef.current += 1;
    cachedBlobRef.current = null;
    setHasCachedAudio(false);
    detachAudioElement(true);
  }, [detachAudioElement]);

  const playBlob = useCallback(
    async (blob: Blob): Promise<PlayAudioResult> => {
      if (!blob || blob.size === 0) {
        const error = createClientVoiceError("PlaybackFailed", "playback");
        onErrorRef.current?.(error);
        return { status: "failed", error };
      }

      const epoch = ++playbackEpochRef.current;
      detachAudioElement(true);

      // Retain strictly the single most recent reproducible audio Blob in memory
      cachedBlobRef.current = blob;
      setHasCachedAudio(true);

      const url = URL.createObjectURL(blob);
      objectUrlRef.current = url;

      const audio = new Audio();
      audio.preload = "auto";
      audio.src = url;
      audioRef.current = audio;

      let startedNotified = false;
      const notifyStarted = () => {
        if (startedNotified || playbackEpochRef.current !== epoch) return;
        startedNotified = true;
        setIsPlaying(true);
        onStartedRef.current?.();
      };

      audio.onplaying = () => {
        notifyStarted();
      };

      audio.onended = () => {
        if (playbackEpochRef.current !== epoch) return;
        detachAudioElement(true);
        onEndedRef.current?.();
      };

      audio.onerror = () => {
        if (playbackEpochRef.current !== epoch) return;
        detachAudioElement(true);
        const error = createClientVoiceError("PlaybackFailed", "playback");
        onErrorRef.current?.(error);
      };

      try {
        await audio.play();
        if (playbackEpochRef.current !== epoch) {
          detachAudioElement(true);
          return { status: "canceled" };
        }
        notifyStarted();
        return { status: "playing" };
      } catch (err) {
        if (playbackEpochRef.current !== epoch || isAbortError(err)) {
          detachAudioElement(true);
          return { status: "canceled" };
        }

        if (isAutoplayBlockedError(err)) {
          // Keep cachedBlobRef intact so manual tap plays without another TTS call!
          detachAudioElement(true);
          const error = createClientVoiceError("PlaybackBlocked", "playback");
          return { status: "blocked", error };
        }

        detachAudioElement(true);
        const error = createClientVoiceError("PlaybackFailed", "playback");
        onErrorRef.current?.(error);
        return { status: "failed", error };
      }
    },
    [detachAudioElement],
  );

  const replayCachedAudio = useCallback(async (): Promise<PlayAudioResult> => {
    const blob = cachedBlobRef.current;
    if (!blob) {
      const error = createClientVoiceError("PlaybackFailed", "playback");
      return { status: "failed", error };
    }
    return playBlob(blob);
  }, [playBlob]);

  useEffect(() => {
    return () => {
      playbackEpochRef.current += 1;
      cachedBlobRef.current = null;
      detachAudioElement(true);
    };
  }, [detachAudioElement]);

  return {
    isPlaying,
    hasCachedAudio,
    playBlob,
    replayCachedAudio,
    stopPlayback,
    clearCachedAudio,
  };
}
