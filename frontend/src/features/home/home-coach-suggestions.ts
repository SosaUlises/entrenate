export type HomeCoachPromptSuggestion = {
  id: string;
  label: string;
  message: string;
};

/**
 * Educational & conversational suggestions for Coach Home V2 (03.C.2).
 * Oriented primarily to beginners without excluding experienced lifters,
 * using natural language instead of internal module names.
 */
export const NO_ROUTINES_PROMPT_SUGGESTIONS: readonly HomeCoachPromptSuggestion[] = [
  {
    id: "training-frequency",
    label: "¿Cuántos días debería entrenar?",
    message: "¿Cuántos días debería entrenar?",
  },
  {
    id: "getting-started",
    label: "¿Qué necesito para empezar?",
    message: "¿Qué necesito para empezar?",
  },
  {
    id: "what-is-rir",
    label: "¿Qué significa entrenar con RIR?",
    message: "¿Qué significa entrenar con RIR?",
  },
];

export const ROUTINES_AVAILABLE_PROMPT_SUGGESTIONS: readonly HomeCoachPromptSuggestion[] = [
  {
    id: "less-time-today",
    label: "Hoy tengo menos tiempo",
    message: "Hoy tengo menos tiempo",
  },
  {
    id: "how-am-i-progressing",
    label: "¿Cómo vengo progresando?",
    message: "¿Cómo vengo progresando?",
  },
  {
    id: "last-session-review",
    label: "¿Cómo me fue la última vez?",
    message: "¿Cómo me fue la última vez?",
  },
];

export const ACTIVE_SESSION_PROMPT_SUGGESTIONS: readonly HomeCoachPromptSuggestion[] = [
  {
    id: "active-what-is-rir",
    label: "¿Qué significa entrenar con RIR?",
    message: "¿Qué significa entrenar con RIR?",
  },
  {
    id: "active-rest-between-sets",
    label: "¿Cuánto debería descansar entre series?",
    message: "¿Cuánto debería descansar entre series?",
  },
  {
    id: "active-when-increase-load",
    label: "¿Cómo sé si puedo subir el peso?",
    message: "¿Cómo sé si puedo subir el peso?",
  },
];
