import type {
  GlobalCoachClarification,
  GlobalCoachProposalStatus,
  GlobalCoachStructuredMetric,
} from "../types/global-coach.types";

export type ProposalStatusTone = "thermal" | "neutral" | "success" | "warning";

export type ProposalStatusPresentation = {
  label: string;
  description: string;
  tone: ProposalStatusTone;
};

export const PROPOSAL_STATUS_PRESENTATIONS: Record<
  GlobalCoachProposalStatus,
  ProposalStatusPresentation
> = {
  PendienteConfirmacion: {
    label: "Pendiente de confirmación",
    description: "Todavía no se realizaron cambios en tu entrenamiento.",
    tone: "thermal",
  },
  Confirmando: {
    label: "Confirmación en curso",
    description: "Estamos procesando la confirmación de esta propuesta.",
    tone: "neutral",
  },
  Ejecutada: {
    label: "Propuesta ejecutada",
    description: "Esta propuesta ya fue confirmada y guardada.",
    tone: "success",
  },
  Cancelada: {
    label: "Propuesta cancelada",
    description: "Esta propuesta fue cancelada y no se aplicó.",
    tone: "neutral",
  },
  Reemplazada: {
    label: "Propuesta reemplazada",
    description: "Existe una propuesta posterior más reciente en esta conversación.",
    tone: "neutral",
  },
  Desactualizada: {
    label: "Propuesta desactualizada",
    description: "Tu contexto deportivo cambió desde que se generó esta propuesta.",
    tone: "warning",
  },
  Expirada: {
    label: "Propuesta vencida",
    description: "Venció el tiempo para revisarla. Podés pedir una nueva cuando quieras.",
    tone: "warning",
  },
  ResultadoIncierto: {
    label: "Resultado por verificar",
    description:
      "No pudimos confirmar si la operación se completó. No se realizó ninguna acción automática.",
    tone: "warning",
  },
};

export function getProposalStatusPresentation(
  status: string | null | undefined,
): ProposalStatusPresentation {
  if (status && status in PROPOSAL_STATUS_PRESENTATIONS) {
    return PROPOSAL_STATUS_PRESENTATIONS[status as GlobalCoachProposalStatus];
  }
  return {
    label: "Estado no disponible",
    description: "No pudimos determinar el estado actual de esta propuesta.",
    tone: "neutral",
  };
}

export type EvidencePresentation = {
  label: string;
  headline: string;
  explanation: string;
};

export function getEvidenceLevelPresentation(
  rawValue: string | null | undefined,
): EvidencePresentation | null {
  const normalized = rawValue?.trim();
  if (!normalized) return null;

  const lower = normalized.toLowerCase();
  if (lower === "suficiente" || lower === "high" || lower === "sufficient") {
    return {
      label: "Suficiente",
      headline: "Hay información comparable suficiente.",
      explanation:
        "Este indicador refleja los datos disponibles para evaluar tu progreso, no la intensidad del esfuerzo.",
    };
  }
  if (lower === "moderada" || lower === "medium" || lower === "moderate") {
    return {
      label: "Moderada",
      headline: "Hay algunos registros comparables.",
      explanation:
        "Sirve como referencia inicial; más entrenamientos registrados darán mayor precisión.",
    };
  }
  if (lower === "limitada" || lower === "low") {
    return {
      label: "Limitada",
      headline: "Todavía sin una tendencia clara.",
      explanation:
        "Necesitamos más registros comparables para evaluar tu evolución; no implica bajo rendimiento.",
    };
  }
  if (lower === "insuficiente" || lower === "none" || lower === "insufficient") {
    return {
      label: "Insuficiente",
      headline: "Todavía sin una tendencia clara.",
      explanation:
        "Aún faltan entrenamientos comparables registrados para evaluar evolución; no significa mal desempeño.",
    };
  }

  return {
    label: normalized,
    headline: "Información disponible para evaluar tu progreso.",
    explanation:
      "Refleja los datos comparables registrados, no la intensidad del esfuerzo.",
  };
}

/**
 * Deduplicates highlights (case-insensitive trimmed) and removes any highlight
 * that exactly duplicates the card subtitle or answer.
 */
export function deduplicateHighlights(
  highlights: readonly string[] | null | undefined,
  ...excludedTexts: (string | null | undefined)[]
): string[] {
  if (!highlights || highlights.length === 0) return [];

  const seen = new Set<string>();
  for (const excluded of excludedTexts) {
    const norm = excluded?.trim().toLowerCase();
    if (norm) seen.add(norm);
  }

  const result: string[] = [];
  for (const item of highlights) {
    const trimmed = item.trim();
    if (!trimmed) continue;
    const key = trimmed.toLowerCase();
    if (seen.has(key)) continue;
    seen.add(key);
    result.push(trimmed);
  }

  return result;
}

/**
 * Determines whether a pre-formatted metric value should use display numeric typography
 * (Space Grotesk tabular) or adaptive text typography (e.g. "Ganar masa muscular").
 */
export function isCompactMetricValue(value: string): boolean {
  const trimmed = value.trim();
  if (trimmed.length === 0 || trimmed.length > 14) return false;
  return /^([~≈]?\d|—|-)/.test(trimmed);
}

export function capitalizeFirst(text: string): string {
  const trimmed = text.trim();
  if (!trimmed) return "";
  return trimmed.charAt(0).toLocaleUpperCase("es-AR") + trimmed.slice(1);
}

/**
 * Formats TrainingProfileCard metrics into natural beginner-friendly Spanish
 * without inventing fields or mutating backend data.
 */
export function formatTrainingProfileView(
  metrics: readonly GlobalCoachStructuredMetric[] | null | undefined,
  fallbackTitle: string,
): {
  title: string;
  primaryMetrics: GlobalCoachStructuredMetric[];
  equipmentLabel: string | null;
} {
  const list = metrics ?? [];
  let title = fallbackTitle;
  const primaryMetrics: GlobalCoachStructuredMetric[] = [];
  let equipmentLabel: string | null = null;

  for (const m of list) {
    const key = m.label.trim().toLowerCase();
    const val = m.value.trim();

    if (key === "objetivo" && val.length > 0) {
      title = capitalizeFirst(val);
      continue;
    }

    if (key === "frecuencia") {
      const daysMatch = /^(\d+)\s*d[ií]as?\/sem$/i.exec(val);
      if (daysMatch) {
        const n = Number(daysMatch[1]);
        primaryMetrics.push({
          label: "Por semana",
          value: `${n} ${n === 1 ? "día" : "días"}`,
        });
      } else {
        primaryMetrics.push({ label: "Por semana", value: val });
      }
      continue;
    }

    if (key === "duración" || key === "duracion") {
      primaryMetrics.push({ label: "Por sesión", value: val });
      continue;
    }

    if (key === "equipamiento") {
      const itemsMatch = /^(\d+)\s*[ií]tems?$/i.exec(val);
      if (itemsMatch) {
        const n = Number(itemsMatch[1]);
        equipmentLabel =
          n === 0
            ? "Sin equipamiento configurado"
            : n === 1
              ? "1 elemento de equipamiento"
              : `${n} elementos de equipamiento`;
      } else {
        equipmentLabel = val;
      }
      continue;
    }

    primaryMetrics.push(m);
  }

  return { title, primaryMetrics, equipmentLabel };
}

/**
 * Conservatively parses backend ActiveRoutineQuery highlight strings of the exact form:
 * "Día 1: Tren superior A (6 ejercicios)"
 * Returns null if the string doesn't match unequivocally (preserving raw text safely).
 */
export type ParsedRoutineDayRow = {
  ordinal: string;
  name: string;
  exercisesLabel: string;
};

export function parseRoutineDayHighlight(raw: string): ParsedRoutineDayRow | null {
  const match = /^D[ií]a\s+(\d+)\s*:\s*(.+?)\s+\((\d+\s+ejercicios?)\)$/i.exec(
    raw.trim(),
  );
  if (!match) return null;

  const num = Number(match[1]);
  const ordinal = Number.isFinite(num) ? String(num).padStart(2, "0") : match[1];
  const name = match[2].trim();
  const exercisesLabel = match[3].trim();
  if (!name) return null;

  return { ordinal, name, exercisesLabel };
}

/**
 * Conservatively parses backend RecentHistory highlight strings of the form:
 * "dd/MM/yyyy · Nombre del entrenamiento (12 series)"
 * Normalizes "0 series" into "Sin series registradas" without hiding the session.
 */
export type ParsedRecentHistoryEntry = {
  date: string;
  name: string;
  setsLabel: string | null;
};

export function formatRecentHistorySetsLabel(rawSets: string | null | undefined): string | null {
  const trimmed = rawSets?.trim();
  if (!trimmed) return null;
  if (/^0\s+series?$/i.test(trimmed)) {
    return "Sin series registradas";
  }
  return trimmed;
}

export function parseRecentHistoryHighlight(
  raw: string,
): ParsedRecentHistoryEntry | null {
  const match = /^(\d{2}\/\d{2}\/\d{4})\s*·\s*(.+?)(?:\s*\(([^()]+)\))?$/.exec(
    raw.trim(),
  );
  if (!match) return null;

  const date = match[1];
  const name = match[2].trim();
  const setsLabel = formatRecentHistorySetsLabel(match[3]);
  if (!name) return null;

  return { date, name, setsLabel };
}

/**
 * Maps technical backend progress metric labels to natural beginner-friendly UI labels.
 */
export function formatProgressMetricLabel(label: string, value: string): string {
  const lower = label.trim().toLowerCase();
  const isOne = value.trim() === "1";

  if (lower === "sesiones analizadas") {
    return isOne ? "Entrenamiento analizado" : "Entrenamientos analizados";
  }
  if (lower === "sesiones comparables") {
    return isOne ? "Entrenamiento comparable" : "Entrenamientos comparables";
  }
  return label;
}

/**
 * Detects if Original and Adapted estimated durations in a session adaptation card
 * are equal (e.g. "~16 min" and "~16 min") so UI never claims time savings.
 */
export function areAdaptationDurationsEqual(
  metrics: readonly GlobalCoachStructuredMetric[] | null | undefined,
): boolean {
  if (!metrics || metrics.length < 2) return false;
  const orig = metrics.find((m) => /original/i.test(m.label))?.value.trim();
  const adapt = metrics.find((m) => /adaptad/i.test(m.label))?.value.trim();
  if (!orig || !adapt) return false;
  return orig.toLowerCase() === adapt.toLowerCase();
}

/**
 * Contract-driven concise clarification prompt for turns with closed selectable options.
 * Uses the persisted clarification semantic code without rewriting DB messages or reactivating chips.
 */
export function getClarificationDisplayAnswer(
  clarification: GlobalCoachClarification | null | undefined,
  answer: string | null | undefined,
  _isLatestTurn: boolean,
): string | null {
  void _isLatestTurn;
  if (clarification && clarification.options.length > 0) {
    if (clarification.code === "select_routine_day") {
      return "¿Qué entrenamiento querés adaptar?";
    }
    if (clarification.code === "select_exercise") {
      return "¿A cuál ejercicio te referís?";
    }
  }
  return answer ?? null;
}
