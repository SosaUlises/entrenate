"use client";

import { Play, RotateCcw, Square } from "lucide-react";
import { useEffect, useRef, useState } from "react";
import { Alert } from "@/components/ui/alert";
import { AudioWaveform, type AudioWaveformDensity } from "@/components/ui/audio-waveform";
import { Button } from "@/components/ui/button";
import { Chip } from "@/components/ui/chip";
import {
  COACH_EXPRESSIONS,
  COACH_GESTURES,
  COACH_OPERATIONAL_STATES,
  CoachEyes,
  type CoachExpression,
  type CoachEyesGestureTrigger,
  type CoachGesture,
  type CoachOperationalState,
} from "@/components/ui/coach-eyes";
import {
  COACH_EYES_NEUTRAL_WIDTH,
  COACH_EYES_VIEWBOX_HEIGHT,
  COACH_EYES_VIEWBOX_WIDTH,
} from "@/components/ui/coach-eyes-geometry";
import { SegmentedControl } from "@/components/ui/segmented-control";
import {
  VOICE_MIC_STATES,
  VoiceMicButton,
  type VoiceMicSize,
  type VoiceMicState,
} from "@/components/ui/voice-mic-button";

const expressionLabels: Record<CoachExpression, string> = {
  neutral: "Neutral",
  attention: "Atención",
  concentration: "Concentración",
  curiosity: "Curiosidad",
  intensity: "Intensidad",
  joy: "Alegría",
  surprise: "Sorpresa",
  relaxed: "Relajado",
  concern: "Preocupación",
};

const operationalLabels: Record<CoachOperationalState, string> = {
  available: "Disponible",
  listening: "Escuchando",
  processing: "Procesando",
  responding: "Respondiendo",
  waitingClarification: "Esperando aclaración",
  waitingConfirmation: "Esperando confirmación",
  executing: "Ejecutando",
  completed: "Completado",
  error: "Interrumpido / Error",
};

const gestureLabels: Record<CoachGesture, string> = {
  blink: "Parpadeo",
  doubleBlink: "Parpadeo doble",
  lookLeft: "Mirada izq.",
  lookRight: "Mirada der.",
  lookUp: "Mirada arriba",
  tilt: "Inclinación",
  nod: "Asentimiento",
  enthusiasm: "Entusiasmo",
  celebrate: "Celebración",
};

const voiceStateLabels: Record<VoiceMicState, string> = {
  available: "Disponible",
  listening: "Escuchando",
  processing: "Procesando",
  responding: "Respondiendo",
  waitingConfirmation: "Esperando confirmación",
  error: "Error",
  disabled: "Deshabilitado",
};

const referenceSizes = [28, 40, 64, 96, 128, 164] as const;

const combinedPresets: ReadonlyArray<{
  description: string;
  expression: CoachExpression;
  gesture?: CoachGesture;
  operationalState: CoachOperationalState;
  title: string;
}> = [
  {
    description: "Respondiendo con sonrisa ocular.",
    expression: "joy",
    operationalState: "responding",
    title: "Respondiendo + Alegría",
  },
  {
    description: "Escuchando una consulta abierta.",
    expression: "curiosity",
    operationalState: "listening",
    title: "Escuchando + Curiosidad",
  },
  {
    description: "Solicitud pendiente sin presión.",
    expression: "neutral",
    operationalState: "waitingConfirmation",
    title: "Confirmación + Neutral",
  },
  {
    description: "Ajuste operativo en curso.",
    expression: "concentration",
    operationalState: "responding",
    title: "Respondiendo + Concentración",
  },
  {
    description: "Registro real confirmado.",
    expression: "joy",
    gesture: "celebrate",
    operationalState: "completed",
    title: "Completado + Celebración",
  },
];

type ContextualScenarioId =
  | "welcome"
  | "listening"
  | "processing"
  | "clarification"
  | "motivation"
  | "achievement"
  | "rest"
  | "discomfort";

const contextualScenarios: ReadonlyArray<{
  description: string;
  id: ContextualScenarioId;
  summary: string;
  title: string;
}> = [
  {
    description: "Neutral con parpadeo ambiental en reposo.",
    id: "welcome",
    summary: "Neutral · Disponible",
    title: "Bienvenida",
  },
  {
    description: "Atención receptiva durante la escucha.",
    id: "listening",
    summary: "Atención · Escuchando",
    title: "Escucha",
  },
  {
    description: "Concentración con mirada ascendente puntual.",
    id: "processing",
    summary: "Concentración · Procesando",
    title: "Procesamiento",
  },
  {
    description: "Curiosidad con inclinación breve para aclarar.",
    id: "clarification",
    summary: "Curiosidad · Aclaración",
    title: "Aclaración",
  },
  {
    description: "Intensidad >< con gesto breve de entusiasmo.",
    id: "motivation",
    summary: "Intensidad · Gesto puntual",
    title: "Motivación",
  },
  {
    description: "Secuencia transitoria: Sorpresa → Alegría + celebración → retorno a Neutral.",
    id: "achievement",
    summary: "Sorpresa → Alegría → Neutral",
    title: "Logro",
  },
  {
    description: "Relajado: silueta elíptica suave en reposo bajo.",
    id: "rest",
    summary: "Relajado · Descanso",
    title: "Descanso",
  },
  {
    description: "Preocupación empática con movimiento contenido, sin presionar.",
    id: "discomfort",
    summary: "Preocupación · Contenido",
    title: "Molestia",
  },
];

type MotionMode = "auto" | "reduced";

export function CoachVoiceLabSection() {
  // Coach Lab state
  const [expression, setExpression] = useState<CoachExpression>("neutral");
  const [operationalState, setOperationalState] =
    useState<CoachOperationalState>("available");
  const [selectedGesture, setSelectedGesture] = useState<CoachGesture>("nod");
  const [gestureTrigger, setGestureTrigger] =
    useState<CoachEyesGestureTrigger | null>(null);
  const [activeScenario, setActiveScenario] = useState<ContextualScenarioId>("welcome");
  const [size, setSize] = useState<number>(128);
  const [ambientMotion, setAmbientMotion] = useState<boolean>(true);
  const [motionMode, setMotionMode] = useState<MotionMode>("auto");
  const [simAudioPercent, setSimAudioPercent] = useState<number>(0);
  const [isSequencePlaying, setIsSequencePlaying] = useState<boolean>(false);
  const scenarioTimeoutsRef = useRef<number[]>([]);

  // Voice Lab state (100% simulated — zero microphone permissions or network calls)
  const [voiceState, setVoiceState] = useState<VoiceMicState>("available");
  const [voiceSize, setVoiceSize] = useState<VoiceMicSize>("immersive");
  const [waveDensity, setWaveDensity] = useState<AudioWaveformDensity>("default");
  const [voiceLog, setVoiceLog] = useState<string>(
    "Escenario en espera. Tocá el micrófono o usá los controles para simular estados.",
  );
  const [simLevels, setSimLevels] = useState<number[]>([]);

  const forcedReducedMotion = motionMode === "reduced";
  const simAudioLevel = simAudioPercent / 100;

  // Demo expression sequence (interruptible immediately on manual click)
  useEffect(() => {
    if (!isSequencePlaying) return;
    const interval = window.setInterval(() => {
      setExpression((current) => {
        const idx = COACH_EXPRESSIONS.indexOf(current);
        return COACH_EXPRESSIONS[(idx + 1) % COACH_EXPRESSIONS.length];
      });
    }, 1100);
    return () => window.clearInterval(interval);
  }, [isSequencePlaying]);

  // Simulated waveform generator ONLY for lab preview when listening/responding
  useEffect(() => {
    if (voiceState !== "listening" && voiceState !== "responding") {
      return;
    }

    if (forcedReducedMotion) {
      return;
    }

    let phase = 0;
    const interval = window.setInterval(() => {
      phase += 0.42;
      const next: number[] = [];
      for (let i = 0; i < 20; i += 1) {
        const centerDist = Math.abs(i - 9.5) / 9.5;
        const bell = 0.25 + 0.75 * Math.cos(centerDist * Math.PI * 0.48);
        const wave =
          0.45 +
          0.35 * Math.sin(phase + i * 0.55) +
          0.2 * Math.cos(phase * 1.4 - i * 0.9);
        next.push(Math.max(0.08, Math.min(1, wave * bell)));
      }
      setSimLevels(next);
    }, 110);

    return () => window.clearInterval(interval);
  }, [forcedReducedMotion, voiceState]);

  function clearScenarioTimeouts() {
    for (const id of scenarioTimeoutsRef.current) {
      window.clearTimeout(id);
    }
    scenarioTimeoutsRef.current = [];
  }

  useEffect(() => clearScenarioTimeouts, []);

  function fireGesture(gesture: CoachGesture) {
    setSelectedGesture(gesture);
    setGestureTrigger((prev) => ({
      gesture,
      id: (typeof prev?.id === "number" ? prev.id : 0) + 1,
    }));
  }

  function runContextualScenario(id: ContextualScenarioId) {
    clearScenarioTimeouts();
    setIsSequencePlaying(false);
    setActiveScenario(id);

    switch (id) {
      case "welcome":
        setExpression("neutral");
        setOperationalState("available");
        setAmbientMotion(true);
        break;
      case "listening":
        setExpression("attention");
        setOperationalState("listening");
        break;
      case "processing":
        setExpression("concentration");
        setOperationalState("processing");
        fireGesture("lookUp");
        break;
      case "clarification":
        setExpression("curiosity");
        setOperationalState("waitingClarification");
        fireGesture("tilt");
        break;
      case "motivation":
        setExpression("intensity");
        setOperationalState("available");
        fireGesture("enthusiasm");
        break;
      case "achievement": {
        setExpression("surprise");
        setOperationalState("completed");
        const toJoy = window.setTimeout(() => {
          setExpression("joy");
          fireGesture("celebrate");
        }, 420);
        const toNeutral = window.setTimeout(() => {
          setExpression("neutral");
          setOperationalState("completed");
        }, 1600);
        scenarioTimeoutsRef.current = [toJoy, toNeutral];
        break;
      }
      case "rest":
        setExpression("relaxed");
        setOperationalState("available");
        break;
      case "discomfort":
        setExpression("concern");
        setOperationalState("waitingClarification");
        fireGesture("tilt");
        break;
    }
  }

  function resetCoachToNeutral() {
    clearScenarioTimeouts();
    setIsSequencePlaying(false);
    setActiveScenario("welcome");
    setExpression("neutral");
    setOperationalState("available");
    setSimAudioPercent(0);
  }

  // Simulated interactive voice transitions
  function handleVoiceStart() {
    setVoiceState("listening");
    setVoiceLog("Simulación: Escuchando al usuario (sin micrófono real). Tocá stop para enviar o X para cancelar.");
  }

  function handleVoiceStopAndSend() {
    setVoiceState("processing");
    setVoiceLog("Simulación: Captura finalizada → Procesando (micrófono cerrado).");
  }

  function handleVoiceCancel() {
    setVoiceState("available");
    setVoiceLog("Simulación: Captura cancelada y descartada sin enviar.");
  }

  function handleVoiceRespond() {
    setVoiceState("responding");
    setVoiceLog("Simulación: Coach respondiendo (onda cerámica). Tocá stop para interrumpir reproducción.");
  }

  function handleVoiceStopResponding() {
    setVoiceState("available");
    setVoiceLog("Simulación: Reproducción interrumpida por el usuario → Disponible.");
  }

  function handleVoiceRetry() {
    setVoiceState("listening");
    setVoiceLog("Simulación: Reintentando captura → Escuchando.");
  }

  const activeSimLevels =
    voiceState === "listening" || voiceState === "responding"
      ? forcedReducedMotion
        ? [0.22, 0.35, 0.5, 0.62, 0.54, 0.42, 0.6, 0.52, 0.38, 0.24]
        : simLevels.length > 0
          ? simLevels
          : [0.25, 0.4, 0.55, 0.68, 0.58, 0.46, 0.62, 0.5, 0.36, 0.24]
      : undefined;

  const waveformVariant =
    voiceState === "listening"
      ? "listening"
      : voiceState === "responding"
        ? "responding"
        : "idle";

  const coachVoiceExpression: CoachExpression =
    voiceState === "listening"
      ? "attention"
      : voiceState === "processing"
        ? "concentration"
        : voiceState === "responding"
          ? "neutral"
          : voiceState === "error"
            ? "concern"
            : "neutral";

  const coachVoiceOperational: CoachOperationalState =
    voiceState === "listening"
      ? "listening"
      : voiceState === "processing"
        ? "processing"
        : voiceState === "responding"
          ? "responding"
          : voiceState === "waitingConfirmation"
            ? "waitingConfirmation"
            : voiceState === "error"
              ? "error"
              : "available";

  const simulatedVoiceAudioScalar =
    voiceState === "listening" || voiceState === "responding"
      ? activeSimLevels
        ? activeSimLevels.reduce((acc, v) => acc + v, 0) / activeSimLevels.length
        : 0.45
      : 0;

  return (
    <section
      aria-labelledby="lab-coach-voice-title"
      className="space-y-10 border-t border-border pt-10"
    >
      <div>
        <span className="inline-flex min-h-7 items-center rounded-full border border-border-strong bg-surface-elevated px-3 text-[0.8125rem] font-medium text-text-secondary">
          Fase 01.B · Simulación local
        </span>
        <h2
          className="mt-3 font-brand text-[1.75rem] font-semibold leading-[1.2] text-text-primary"
          id="lab-coach-voice-title"
        >
          Coach Identity &amp; Voice UI
        </h2>
        <p className="mt-1.5 max-w-xl text-sm leading-6 text-text-secondary">
          El Coach no tiene un avatar: tiene presencia. Laboratorio interactivo sobre las primitivas reales{" "}
          <code className="text-text-primary">CoachEyes</code>,{" "}
          <code className="text-text-primary">VoiceMicButton</code> y{" "}
          <code className="text-text-primary">AudioWaveform</code>.
        </p>
      </div>

      {/* ================= COACH LAB ================= */}
      <div className="space-y-6">
        <div className="flex flex-wrap items-end justify-between gap-3">
          <div>
            <h3 className="font-brand text-[1.375rem] font-semibold leading-[1.3] text-text-primary">
              Coach Lab
            </h3>
            <p className="mt-1 text-sm text-text-secondary">
              Cambiá rápido entre expresiones para verificar el Organic Morph interrumpible desde la geometría en curso.
            </p>
          </div>
          <div className="flex flex-wrap gap-2">
            <Button
              onClick={() => {
                clearScenarioTimeouts();
                setIsSequencePlaying((value) => !value);
              }}
              size="sm"
              variant="secondary"
            >
              {isSequencePlaying ? (
                <>
                  <Square aria-hidden="true" className="fill-current" />
                  Detener secuencia
                </>
              ) : (
                <>
                  <Play aria-hidden="true" className="fill-current" />
                  Secuencia 9 expresiones
                </>
              )}
            </Button>
            <Button onClick={resetCoachToNeutral} size="sm" variant="outline">
              <RotateCcw aria-hidden="true" />
              Volver a neutral
            </Button>
          </div>
        </div>

        {/* Interactive Hero Stage */}
        <div className="flex min-h-56 flex-col items-center justify-center gap-5 rounded-container border border-border bg-background px-5 py-8">
          <CoachEyes
            ambientMotion={ambientMotion}
            audioLevel={simAudioLevel}
            expression={expression}
            gesture={gestureTrigger}
            operationalState={operationalState}
            reducedMotion={forcedReducedMotion ? true : undefined}
            size={size}
          />
          <div className="flex flex-wrap items-center justify-center gap-2 text-[0.8125rem] text-text-secondary">
            <span className="rounded-full border border-border bg-surface px-3 py-1 font-medium text-text-primary">
              Expresión: {expressionLabels[expression]}
            </span>
            <span className="rounded-full border border-border bg-surface px-3 py-1 font-medium text-text-secondary">
              Estado: {operationalLabels[operationalState]}
            </span>
            <span className="rounded-full border border-border bg-surface px-3 py-1 tabular-data text-text-muted">
              Ojos {size} px · SVG{" "}
              {Math.round((size / COACH_EYES_NEUTRAL_WIDTH) * COACH_EYES_VIEWBOX_WIDTH)}×
              {Math.round((size / COACH_EYES_NEUTRAL_WIDTH) * COACH_EYES_VIEWBOX_HEIGHT)} px
            </span>
          </div>
        </div>

        {/* Contextual Scenarios (local demonstration) */}
        <div className="space-y-3 rounded-card border border-border bg-surface p-4 sm:p-5">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div>
              <p className="text-[0.8125rem] font-semibold text-text-muted">
                Escenarios contextuales (demostración local transitoria)
              </p>
              <p className="mt-0.5 text-[0.8125rem] text-text-secondary">
                {contextualScenarios.find((s) => s.id === activeScenario)?.description}
              </p>
            </div>
            <Button
              onClick={() => runContextualScenario(activeScenario)}
              size="sm"
              variant="secondary"
            >
              Repetir escenario
            </Button>
          </div>
          <div className="flex flex-wrap gap-2">
            {contextualScenarios.map((scenario) => (
              <Chip
                key={scenario.id}
                onClick={() => runContextualScenario(scenario.id)}
                selected={activeScenario === scenario.id}
                showCheck={false}
              >
                {scenario.title}
              </Chip>
            ))}
          </div>
        </div>

        {/* Controls Grid */}
        <div className="space-y-5 rounded-card border border-border bg-surface p-4 sm:p-5">
          {/* 9 Expressions */}
          <div>
            <p className="mb-2.5 text-[0.8125rem] font-semibold text-text-muted">
              1. Expresión emocional (9 geometrías con Organic Morph · 320 ms)
            </p>
            <div className="flex flex-wrap gap-2">
              {COACH_EXPRESSIONS.map((item) => (
                <Chip
                  key={item}
                  onClick={() => {
                    clearScenarioTimeouts();
                    setIsSequencePlaying(false);
                    setExpression(item);
                  }}
                  selected={expression === item}
                  showCheck={false}
                >
                  {expressionLabels[item]}
                </Chip>
              ))}
            </div>
          </div>

          {/* 9 Operational States */}
          <div className="border-t border-border pt-4">
            <p className="mb-2.5 text-[0.8125rem] font-semibold text-text-muted">
              2. Estado operativo (independiente de la emoción)
            </p>
            <div className="flex flex-wrap gap-2">
              {COACH_OPERATIONAL_STATES.map((item) => (
                <Chip
                  key={item}
                  onClick={() => setOperationalState(item)}
                  selected={operationalState === item}
                  showCheck={false}
                >
                  {operationalLabels[item]}
                </Chip>
              ))}
            </div>
          </div>

          {/* Gestures */}
          <div className="border-t border-border pt-4">
            <div className="mb-2.5 flex flex-wrap items-center justify-between gap-2">
              <p className="text-[0.8125rem] font-semibold text-text-muted">
                3. Gestualidad puntual (retorna a la expresión contextual)
              </p>
              <Button
                onClick={() => fireGesture(selectedGesture)}
                size="sm"
                variant="secondary"
              >
                Repetir: {gestureLabels[selectedGesture]}
              </Button>
            </div>
            <div className="flex flex-wrap gap-2">
              {COACH_GESTURES.map((item) => (
                <Chip
                  key={item}
                  onClick={() => fireGesture(item)}
                  variant="suggestion"
                >
                  {gestureLabels[item]}
                </Chip>
              ))}
            </div>
          </div>

          {/* Size, Motion & Simulated Audio */}
          <div className="grid gap-4 border-t border-border pt-4 sm:grid-cols-2">
            <div>
              <p className="mb-2 text-[0.8125rem] font-semibold text-text-muted">
                Tamaño de referencia (px)
              </p>
              <div className="flex flex-wrap gap-1.5">
                {referenceSizes.map((s) => (
                  <Chip
                    key={s}
                    onClick={() => setSize(s)}
                    selected={size === s}
                    showCheck={false}
                  >
                    {s} px
                  </Chip>
                ))}
              </div>
            </div>

            <div className="space-y-3">
              <div className="flex flex-wrap items-center gap-3">
                <Chip
                  onClick={() => setAmbientMotion((value) => !value)}
                  selected={ambientMotion}
                >
                  Parpadeo ambiental (4–9 s)
                </Chip>
                <SegmentedControl<MotionMode>
                  ariaLabel="Modo de movimiento del laboratorio"
                  onChange={setMotionMode}
                  options={[
                    { label: "Movimiento normal", value: "auto" },
                    { label: "Reducido", value: "reduced" },
                  ]}
                  value={motionMode}
                />
              </div>

              <div>
                <div className="flex items-center justify-between text-[0.8125rem]">
                  <label className="font-semibold text-text-muted" htmlFor="coach-sim-audio">
                    Intensidad de audio simulada (solo laboratorio)
                  </label>
                  <span className="tabular-data font-semibold text-text-primary">
                    {simAudioPercent}%
                  </span>
                </div>
                <input
                  className="mt-2 h-2 w-full cursor-pointer accent-thermal-accent"
                  id="coach-sim-audio"
                  max={100}
                  min={0}
                  onChange={(event) => setSimAudioPercent(Number(event.target.value))}
                  type="range"
                  value={simAudioPercent}
                />
              </div>
            </div>
          </div>
        </div>

        {/* Neutral Presence & Multi-Size Comparison */}
        <div className="grid gap-4 sm:grid-cols-2">
          <div className="flex flex-col items-center justify-center gap-4 rounded-card border border-border bg-background p-6 text-center">
            <p className="text-[0.8125rem] font-semibold text-text-muted">
              Escenario de presencia neutral
            </p>
            <CoachEyes
              ambientMotion={ambientMotion}
              expression="neutral"
              operationalState="available"
              reducedMotion={forcedReducedMotion ? true : undefined}
              size={128}
            />
            <p className="text-sm text-text-secondary">
              Dos círculos cerámicos en reposo con parpadeo orgánico variable.
            </p>
          </div>

          <div className="rounded-card border border-border bg-surface p-5">
            <p className="text-[0.8125rem] font-semibold text-text-muted">
              Comparación simultánea por ancho visible de ojos (SVG incluye margen para gestos)
            </p>
            <div className="mt-4 flex flex-wrap items-end justify-between gap-3">
              {referenceSizes.map((sampleSize) => (
                <div className="flex flex-col items-center gap-1.5" key={sampleSize}>
                  <CoachEyes
                    ambientMotion={sampleSize > 36 && ambientMotion}
                    expression={expression}
                    label={sampleSize === 28 ? "Coach" : undefined}
                    operationalState={operationalState}
                    reducedMotion={forcedReducedMotion ? true : undefined}
                    size={sampleSize}
                  />
                  <span className="tabular-data text-[0.8125rem] text-text-muted">
                    {sampleSize}px
                  </span>
                </div>
              ))}
            </div>
          </div>
        </div>

        {/* Combined Expression x Operational State Examples */}
        <div>
          <p className="mb-3 text-[0.8125rem] font-semibold text-text-muted">
            Separación emoción × estado operativo (combinaciones reales)
          </p>
          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
            {combinedPresets.map((preset) => (
              <button
                className="flex items-center gap-4 rounded-card border border-border bg-surface-elevated p-4 text-left transition-colors duration-[var(--motion-standard)] hover:border-border-strong hover:bg-surface-active focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus"
                key={preset.title}
                onClick={() => {
                  clearScenarioTimeouts();
                  setIsSequencePlaying(false);
                  setExpression(preset.expression);
                  setOperationalState(preset.operationalState);
                  if (preset.gesture) {
                    fireGesture(preset.gesture);
                  }
                }}
                type="button"
              >
                <CoachEyes
                  ambientMotion={false}
                  expression={preset.expression}
                  operationalState={preset.operationalState}
                  reducedMotion={forcedReducedMotion ? true : undefined}
                  size={48}
                />
                <div className="min-w-0">
                  <p className="text-sm font-semibold text-text-primary">{preset.title}</p>
                  <p className="mt-0.5 text-[0.8125rem] text-text-secondary">
                    {preset.description}
                  </p>
                </div>
              </button>
            ))}
          </div>
        </div>
      </div>

      {/* ================= VOICE LAB ================= */}
      <div className="space-y-6 border-t border-border pt-8">
        <div>
          <h3 className="font-brand text-[1.375rem] font-semibold leading-[1.3] text-text-primary">
            Voice Lab
          </h3>
          <p className="mt-1 text-sm text-text-secondary">
            Primitivas visuales <code className="text-text-primary">VoiceMicButton</code> y{" "}
            <code className="text-text-primary">AudioWaveform</code>.
          </p>
        </div>

        <Alert title="Demostración 100% simulada" variant="info">
          Este laboratorio no solicita permisos de micrófono, no captura audio real, no reproduce voz ni realiza peticiones a proveedores de IA.
        </Alert>

        {/* Interactive Simulated Scenario */}
        <div className="space-y-5 rounded-container border border-border bg-surface-elevated p-5">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <p className="text-sm font-semibold text-text-primary">
              Escenario interactivo: {voiceStateLabels[voiceState]}
            </p>
            <div className="flex flex-wrap gap-2">
              <SegmentedControl<VoiceMicSize>
                ariaLabel="Tamaño de VoiceMicButton"
                onChange={setVoiceSize}
                options={[
                  { label: "44 px", value: "compact" },
                  { label: "56 px", value: "primary" },
                  { label: "76 px", value: "immersive" },
                ]}
                value={voiceSize}
              />
              <SegmentedControl<AudioWaveformDensity>
                ariaLabel="Densidad de AudioWaveform"
                onChange={setWaveDensity}
                options={[
                  { label: "Compacta", value: "compact" },
                  { label: "Estándar", value: "default" },
                  { label: "Inmersiva", value: "immersive" },
                ]}
                value={waveDensity}
              />
            </div>
          </div>

          <div className="flex min-h-48 flex-col items-center justify-center gap-5 rounded-card border border-border bg-background px-4 py-6 text-center">
            <CoachEyes
              ambientMotion={ambientMotion}
              audioLevel={simulatedVoiceAudioScalar}
              expression={coachVoiceExpression}
              operationalState={coachVoiceOperational}
              reducedMotion={forcedReducedMotion ? true : undefined}
              size={84}
            />

            <AudioWaveform
              density={waveDensity}
              levels={activeSimLevels}
              reducedMotion={forcedReducedMotion}
              variant={waveformVariant}
            />

            <VoiceMicButton
              onCancelCapture={handleVoiceCancel}
              onRetry={handleVoiceRetry}
              onStartListening={handleVoiceStart}
              onStopListening={handleVoiceStopAndSend}
              onStopResponding={handleVoiceStopResponding}
              size={voiceSize}
              state={voiceState}
            />

            {voiceState === "waitingConfirmation" ? (
              <div className="flex flex-wrap items-center justify-center gap-2 pt-1">
                <Button
                  onClick={() => {
                    setVoiceState("available");
                    setVoiceLog("Simulación: Confirmación explícita por botón → Disponible.");
                  }}
                  size="sm"
                  variant="primary"
                >
                  Confirmar propuesta (simulado)
                </Button>
                <Button
                  onClick={() => {
                    setVoiceState("available");
                    setVoiceLog("Simulación: Propuesta cancelada → Disponible.");
                  }}
                  size="sm"
                  variant="outline"
                >
                  Cancelar
                </Button>
              </div>
            ) : null}

            <p className="max-w-md text-[0.8125rem] leading-5 text-text-secondary" role="status">
              {voiceLog}
            </p>
          </div>

          {/* Direct State Triggers */}
          <div>
            <p className="mb-2 text-[0.8125rem] font-semibold text-text-muted">
              Saltar a estado del escenario simulado
            </p>
            <div className="flex flex-wrap gap-2">
              <Chip
                onClick={() => {
                  setVoiceState("available");
                  setVoiceLog("Simulación: Disponible.");
                }}
                selected={voiceState === "available"}
                showCheck={false}
              >
                1. Disponible
              </Chip>
              <Chip
                onClick={handleVoiceStart}
                selected={voiceState === "listening"}
                showCheck={false}
              >
                2. Escuchando
              </Chip>
              <Chip
                onClick={handleVoiceStopAndSend}
                selected={voiceState === "processing"}
                showCheck={false}
              >
                3. Procesando
              </Chip>
              <Chip
                onClick={handleVoiceRespond}
                selected={voiceState === "responding"}
                showCheck={false}
              >
                4. Respondiendo
              </Chip>
              <Chip
                onClick={() => {
                  setVoiceState("waitingConfirmation");
                  setVoiceLog(
                    "Simulación: Esperando confirmación. Pulsar el micrófono no confirma la operación.",
                  );
                }}
                selected={voiceState === "waitingConfirmation"}
                showCheck={false}
              >
                Esperando confirmación
              </Chip>
              <Chip
                onClick={() => {
                  setVoiceState("error");
                  setVoiceLog("Simulación: Error de captura/red con opción explícita de reintento.");
                }}
                selected={voiceState === "error"}
                showCheck={false}
              >
                Error
              </Chip>
              <Chip
                onClick={() => {
                  setVoiceState("disabled");
                  setVoiceLog("Simulación: Control deshabilitado sin interacciones activas.");
                }}
                selected={voiceState === "disabled"}
                showCheck={false}
              >
                Deshabilitado
              </Chip>
            </div>
          </div>
        </div>

        {/* Full Matrix of VoiceMicButton States & Sizes + Waveforms */}
        <div className="grid gap-4 sm:grid-cols-2">
          <div className="rounded-card border border-border bg-surface p-5">
            <p className="text-[0.8125rem] font-semibold text-text-muted">
              Todos los estados de VoiceMicButton (56 px)
            </p>
            <div className="mt-4 grid grid-cols-2 gap-4 sm:grid-cols-3">
              {VOICE_MIC_STATES.map((item) => (
                <div className="flex flex-col items-center gap-2 text-center" key={item}>
                  <VoiceMicButton size="primary" state={item} />
                  <span className="text-[0.8125rem] text-text-secondary">
                    {voiceStateLabels[item]}
                  </span>
                </div>
              ))}
            </div>
          </div>

          <div className="space-y-5 rounded-card border border-border bg-surface p-5">
            <div>
              <p className="text-[0.8125rem] font-semibold text-text-muted">
                Tamaños (44 / 56 / 76 px)
              </p>
              <div className="mt-3 flex flex-wrap items-center gap-4">
                <div className="flex flex-col items-center gap-1.5">
                  <VoiceMicButton size="compact" state="available" />
                  <span className="tabular-data text-[0.8125rem] text-text-muted">44 px</span>
                </div>
                <div className="flex flex-col items-center gap-1.5">
                  <VoiceMicButton size="primary" state="listening" />
                  <span className="tabular-data text-[0.8125rem] text-text-muted">56 px</span>
                </div>
                <div className="flex flex-col items-center gap-1.5">
                  <VoiceMicButton size="immersive" state="responding" />
                  <span className="tabular-data text-[0.8125rem] text-text-muted">76 px</span>
                </div>
              </div>
            </div>

            <div className="space-y-3 border-t border-border pt-4">
              <p className="text-[0.8125rem] font-semibold text-text-muted">
                AudioWaveform (niveles simulados estáticos)
              </p>
              <div className="flex items-center justify-between gap-3 rounded-control border border-border bg-background px-3 py-2.5">
                <span className="text-[0.8125rem] text-text-secondary">Escucha (Térmico)</span>
                <AudioWaveform
                  density="compact"
                  level={0.78}
                  reducedMotion={forcedReducedMotion}
                  variant="listening"
                />
              </div>
              <div className="flex items-center justify-between gap-3 rounded-control border border-border bg-background px-3 py-2.5">
                <span className="text-[0.8125rem] text-text-secondary">Coach (Cerámica)</span>
                <AudioWaveform
                  density="compact"
                  level={0.68}
                  reducedMotion={forcedReducedMotion}
                  variant="responding"
                />
              </div>
              <div className="flex items-center justify-between gap-3 rounded-control border border-border bg-background px-3 py-2.5">
                <span className="text-[0.8125rem] text-text-secondary">Sin audio (Idle)</span>
                <AudioWaveform density="compact" variant="idle" />
              </div>
            </div>
          </div>
        </div>
      </div>
    </section>
  );
}
