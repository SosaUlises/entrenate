import assert from "node:assert/strict";
import fs from "node:fs";
import { registerHooks } from "node:module";
import path from "node:path";
import test from "node:test";
import { fileURLToPath, pathToFileURL } from "node:url";

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const SRC_ROOT = path.resolve(__dirname, "../../../..");

function resolveFileWithExtensions(candidatePath) {
  const candidates = [
    candidatePath,
    `${candidatePath}.ts`,
    `${candidatePath}.tsx`,
    `${candidatePath}.mjs`,
    `${candidatePath}.js`,
    path.join(candidatePath, "index.ts"),
    path.join(candidatePath, "index.tsx"),
  ];
  for (const fullPath of candidates) {
    if (fs.existsSync(fullPath) && fs.statSync(fullPath).isFile()) {
      return pathToFileURL(fullPath).href;
    }
  }
  return null;
}

registerHooks({
  resolve(specifier, context, nextResolve) {
    if (specifier.startsWith("@/")) {
      const target = path.join(SRC_ROOT, specifier.slice(2));
      const resolved = resolveFileWithExtensions(target);
      if (resolved) return { shortCircuit: true, url: resolved };
    }
    if (
      (specifier.startsWith("./") || specifier.startsWith("../")) &&
      context.parentURL?.startsWith("file://")
    ) {
      const parentDir = path.dirname(fileURLToPath(context.parentURL));
      const target = path.resolve(parentDir, specifier);
      const resolved = resolveFileWithExtensions(target);
      if (resolved) return { shortCircuit: true, url: resolved };
    }
    return nextResolve(specifier, context);
  },
});

const types = await import("../types/global-coach.types.ts");
const validation = await import("../utils/global-coach-validation.ts");
const structured = await import("../utils/global-coach-structured.ts");

test("all 7 valid structuredContent kinds normalize cleanly and unknown kinds degrade to null", () => {
  for (const kind of types.GLOBAL_COACH_STRUCTURED_KINDS) {
    const normalized = validation.normalizeStructuredContent({
      schemaVersion: 1,
      kind,
      title: `Título ${kind}`,
      subtitle: null,
      metrics: [{ label: "Métrica", value: "3" }],
      highlights: ["Item 1"],
    });
    assert.equal(normalized?.kind, kind);
    assert.equal(normalized?.title, `Título ${kind}`);
  }

  assert.equal(
    validation.normalizeStructuredContent({
      schemaVersion: 1,
      kind: "invented_chart_widget",
      title: "Fake",
    }),
    null,
  );
  assert.equal(
    validation.normalizeStructuredContent({
      schemaVersion: 2,
      kind: "training_profile",
      title: "Future",
    }),
    null,
  );
});

test("deduplicateHighlights removes empty strings, exact duplicates, and subtitle/answer duplicates", () => {
  const result = structured.deduplicateHighlights(
    [
      "  ",
      "Todavía no hay suficientes sesiones comparables.",
      "Mantené el registro de carga, reps y RIR.",
      "mantené el registro de carga, reps y rir.",
      "Respuesta exacta repetida",
    ],
    "Todavía no hay suficientes sesiones comparables.",
    "Respuesta exacta repetida",
  );
  assert.deepEqual(result, ["Mantené el registro de carga, reps y RIR."]);
});

test("getProposalStatusPresentation maps all 8 backend proposal states plus unknown safely", () => {
  for (const status of types.GLOBAL_COACH_PROPOSAL_STATUSES) {
    const info = structured.getProposalStatusPresentation(status);
    assert.ok(info.label.length > 0);
    assert.ok(info.description.length > 0);
  }

  const pending = structured.getProposalStatusPresentation("PendienteConfirmacion");
  assert.equal(pending.label, "Pendiente de confirmación");
  assert.equal(pending.tone, "thermal");

  const uncertain = structured.getProposalStatusPresentation("ResultadoIncierto");
  assert.equal(uncertain.label, "Resultado por verificar");
  assert.equal(uncertain.tone, "warning");
  assert.ok(!/confirmad|aplicad/i.test(uncertain.label));

  const unknown = structured.getProposalStatusPresentation("FuturoEstado");
  assert.equal(unknown.label, "Estado no disponible");
  assert.equal(unknown.tone, "neutral");
});

test("getEvidenceLevelPresentation distinguishes data availability from effort intensity", () => {
  const levels = ["Suficiente", "Moderada", "Limitada", "Insuficiente"];
  for (const level of levels) {
    const info = structured.getEvidenceLevelPresentation(level);
    assert.equal(info?.label, level);
    assert.ok(info && info.headline.length > 5);
    assert.ok(info && info.explanation.length > 10);
  }
  const suf = structured.getEvidenceLevelPresentation("Suficiente");
  assert.match(suf.explanation, /no la intensidad del esfuerzo/i);
  assert.doesNotMatch(suf.headline, /sin una tendencia clara/i);

  const lim = structured.getEvidenceLevelPresentation("Limitada");
  assert.equal(lim.headline, "Todavía sin una tendencia clara.");

  const ins = structured.getEvidenceLevelPresentation("Insuficiente");
  assert.equal(ins.headline, "Todavía sin una tendencia clara.");

  assert.equal(structured.getEvidenceLevelPresentation(""), null);
});

test("formatTrainingProfileView promotes Objetivo to title and humanizes frequency, duration, and equipment", () => {
  const view = structured.formatTrainingProfileView(
    [
      { label: "Objetivo", value: "ganar masa muscular" },
      { label: "Frecuencia", value: "4 días/sem" },
      { label: "Duración", value: "60 min" },
      { label: "Equipamiento", value: "9 ítems" },
    ],
    "Perfil de entrenamiento",
  );

  assert.equal(view.title, "Ganar masa muscular");
  assert.deepEqual(view.primaryMetrics, [
    { label: "Por semana", value: "4 días" },
    { label: "Por sesión", value: "60 min" },
  ]);
  assert.equal(view.equipmentLabel, "9 elementos de equipamiento");

  const emptyEq = structured.formatTrainingProfileView(
    [{ label: "Equipamiento", value: "0 ítems" }],
    "Perfil de entrenamiento",
  );
  assert.equal(emptyEq.title, "Perfil de entrenamiento");
  assert.equal(emptyEq.equipmentLabel, "Sin equipamiento configurado");

  const singleEq = structured.formatTrainingProfileView(
    [
      { label: "Frecuencia", value: "1 día/sem" },
      { label: "Equipamiento", value: "1 ítem" },
    ],
    "Perfil de entrenamiento",
  );
  assert.deepEqual(singleEq.primaryMetrics, [{ label: "Por semana", value: "1 día" }]);
  assert.equal(singleEq.equipmentLabel, "1 elemento de equipamiento");
});

test("parseRoutineDayHighlight parses exact active-routine rows and falls back to null for schedules", () => {
  assert.deepEqual(
    structured.parseRoutineDayHighlight("Día 1: Tren superior A (6 ejercicios)"),
    {
      ordinal: "01",
      name: "Tren superior A",
      exercisesLabel: "6 ejercicios",
    },
  );
  assert.deepEqual(
    structured.parseRoutineDayHighlight("Día 10: Piernas (1 ejercicio)"),
    {
      ordinal: "10",
      name: "Piernas",
      exercisesLabel: "1 ejercicio",
    },
  );
  assert.equal(structured.parseRoutineDayHighlight("Lunes: Tren superior A"), null);
});

test("isCompactMetricValue separates numeric metrics from long textual values like Objetivo", () => {
  assert.equal(structured.isCompactMetricValue("4"), true);
  assert.equal(structured.isCompactMetricValue("4 días"), true);
  assert.equal(structured.isCompactMetricValue("4/4"), true);
  assert.equal(structured.isCompactMetricValue("~37 min"), true);
  assert.equal(structured.isCompactMetricValue("60 min"), true);
  assert.equal(structured.isCompactMetricValue("—"), true);
  assert.equal(structured.isCompactMetricValue("Ganar masa muscular"), false);
  assert.equal(structured.isCompactMetricValue("Ganar masa muscular y fuerza"), false);
});

test("parseRecentHistoryHighlight normalizes 0 series and preserves valid set counts", () => {
  const parsed = structured.parseRecentHistoryHighlight("04/12/2026 · Día 1 · Empuje (12 series)");
  assert.deepEqual(parsed, {
    date: "04/12/2026",
    name: "Día 1 · Empuje",
    setsLabel: "12 series",
  });

  const zeroSets = structured.parseRecentHistoryHighlight("03/12/2026 · Piernas (0 series)");
  assert.deepEqual(zeroSets, {
    date: "03/12/2026",
    name: "Piernas",
    setsLabel: "Sin series registradas",
  });

  // Unstructured string falls back to null so UI preserves verbatim text
  assert.equal(structured.parseRecentHistoryHighlight("Sesión libre sin formato fecha"), null);
});

test("formatProgressMetricLabel uses beginner-friendly singular and plural Spanish labels", () => {
  assert.equal(
    structured.formatProgressMetricLabel("Sesiones analizadas", "4"),
    "Entrenamientos analizados",
  );
  assert.equal(
    structured.formatProgressMetricLabel("Sesiones analizadas", "1"),
    "Entrenamiento analizado",
  );
  assert.equal(
    structured.formatProgressMetricLabel("Sesiones comparables", "0"),
    "Entrenamientos comparables",
  );
  assert.equal(
    structured.formatProgressMetricLabel("Sesiones comparables", "1"),
    "Entrenamiento comparable",
  );
  assert.equal(structured.formatProgressMetricLabel("Otra métrica", "3"), "Otra métrica");
});

test("areAdaptationDurationsEqual detects equal original and adapted estimates", () => {
  assert.equal(
    structured.areAdaptationDurationsEqual([
      { label: "Original est.", value: "~16 min" },
      { label: "Adaptada est.", value: "~16 min" },
    ]),
    true,
  );
  assert.equal(
    structured.areAdaptationDurationsEqual([
      { label: "Original est.", value: "~45 min" },
      { label: "Adaptada est.", value: "~32 min" },
    ]),
    false,
  );
});

test("getClarificationDisplayAnswer applies concise contract-driven prompts coherently using semantic codes", () => {
  const dayClarification = {
    code: "select_routine_day",
    question: "¿Qué día de tu rutina querés adaptar: Día 1, Día 2?",
    options: ["Día 1", "Día 2"],
  };
  assert.equal(
    structured.getClarificationDisplayAnswer(dayClarification, dayClarification.question, true),
    "¿Qué entrenamiento querés adaptar?",
  );
  // Resolved turns with persisted semantic clarification code stay concise too
  assert.equal(
    structured.getClarificationDisplayAnswer(dayClarification, dayClarification.question, false),
    "¿Qué entrenamiento querés adaptar?",
  );

  // Unknown clarification code preserves backend answer verbatim
  assert.equal(
    structured.getClarificationDisplayAnswer(
      { code: "custom_code", question: "Pregunta específica", options: ["A"] },
      "Pregunta específica",
      false,
    ),
    "Pregunta específica",
  );

  const exerciseClarification = {
    code: "select_exercise",
    question: "¿A cuál ejercicio te referís: Press banca con barra o Press banca con mancuernas?",
    options: ["Press banca con barra", "Press banca con mancuernas"],
  };
  assert.equal(
    structured.getClarificationDisplayAnswer(exerciseClarification, exerciseClarification.question, true),
    "¿A cuál ejercicio te referís?",
  );
});
