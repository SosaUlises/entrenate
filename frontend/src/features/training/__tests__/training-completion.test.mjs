import assert from "node:assert/strict";
import test from "node:test";
import { buildTrainingCompletionSummary } from "../training-completion-summary.ts";
import { formatSetPositionLabel } from "../training-set-validation.ts";

function makeSet(numeroSerie) {
  return {
    id: `s-${numeroSerie}`,
    numeroSerie,
    peso: 70,
    repeticiones: 10,
    rir: 2,
    completada: true,
    fechaHoraRegistro: "2026-12-09T10:10:00Z",
  };
}

function makeSession(ejercicios) {
  return {
    id: "sess-1",
    rutinaId: "rut-1",
    diaRutinaId: "dia-1",
    estado: 1,
    horaInicio: "2026-12-09T10:00:00Z",
    horaFin: null,
    ejercicios,
  };
}

test("buildTrainingCompletionSummary classifies fully completed session accurately", () => {
  const session = makeSession([
    {
      id: "e1",
      ejercicioId: "ex-1",
      nombre: "Press banca",
      orden: 1,
      seriesObjetivo: 2,
      repeticionesMinimasObjetivo: 8,
      repeticionesMaximasObjetivo: 10,
      rirObjetivoMinimo: 2,
      rirObjetivoMaximo: 3,
      descansoObjetivoSegundos: 90,
      notas: null,
      omitido: false,
      series: [makeSet(1), makeSet(2)],
    },
    {
      id: "e2",
      ejercicioId: "ex-2",
      nombre: "Remo con barra",
      orden: 2,
      seriesObjetivo: 2,
      repeticionesMinimasObjetivo: 8,
      repeticionesMaximasObjetivo: 10,
      rirObjetivoMinimo: 2,
      rirObjetivoMaximo: 3,
      descansoObjetivoSegundos: 90,
      notas: null,
      omitido: false,
      series: [makeSet(1), makeSet(2)],
    },
  ]);

  const summary = buildTrainingCompletionSummary(session);
  assert.equal(summary.kind, "complete");
  assert.equal(summary.completedExercises, 2);
  assert.equal(summary.totalExercises, 2);
  assert.equal(summary.registeredSets, 4);
  assert.equal(summary.plannedSets, 4);
  assert.equal(summary.pendingSets, 0);
  assert.equal(summary.readyTitle, "Entrenamiento completado");
  assert.equal(summary.confirmLabel, "Finalizar entrenamiento");
});

test("buildTrainingCompletionSummary classifies partial session with pending sets honestly", () => {
  const session = makeSession([
    {
      id: "e1",
      ejercicioId: "ex-1",
      nombre: "Press banca",
      orden: 1,
      seriesObjetivo: 3,
      repeticionesMinimasObjetivo: 8,
      repeticionesMaximasObjetivo: 10,
      rirObjetivoMinimo: 2,
      rirObjetivoMaximo: 3,
      descansoObjetivoSegundos: 90,
      notas: null,
      omitido: false,
      series: [makeSet(1)],
    },
  ]);

  const summary = buildTrainingCompletionSummary(session);
  assert.equal(summary.kind, "partial");
  assert.equal(summary.completedExercises, 0);
  assert.equal(summary.registeredSets, 1);
  assert.equal(summary.plannedSets, 3);
  assert.equal(summary.pendingSets, 2);
  assert.equal(summary.sheetTitle, "¿Finalizar entrenamiento parcial?");
  assert.equal(summary.confirmLabel, "Finalizar igual");
});

test("buildTrainingCompletionSummary classifies session with omitted exercises as partial", () => {
  const session = makeSession([
    {
      id: "e1",
      ejercicioId: "ex-1",
      nombre: "Press banca",
      orden: 1,
      seriesObjetivo: 2,
      repeticionesMinimasObjetivo: 8,
      repeticionesMaximasObjetivo: 10,
      rirObjetivoMinimo: 2,
      rirObjetivoMaximo: 3,
      descansoObjetivoSegundos: 90,
      notas: null,
      omitido: false,
      series: [makeSet(1), makeSet(2)],
    },
    {
      id: "e2",
      ejercicioId: "ex-2",
      nombre: "Remo con barra",
      orden: 2,
      seriesObjetivo: 2,
      repeticionesMinimasObjetivo: 8,
      repeticionesMaximasObjetivo: 10,
      rirObjetivoMinimo: 2,
      rirObjetivoMaximo: 3,
      descansoObjetivoSegundos: 90,
      notas: null,
      omitido: true,
      series: [],
    },
  ]);

  const summary = buildTrainingCompletionSummary(session);
  assert.equal(summary.kind, "partial");
  assert.equal(summary.completedExercises, 1);
  assert.equal(summary.omittedExercises, 1);
  assert.equal(summary.pendingSets, 0);
  assert.equal(summary.readyTitle, "Entrenamiento listo");
  assert.match(summary.readySubtitle, /1 omitido/);
});

test("buildTrainingCompletionSummary classifies zero-sets session as empty without false completion", () => {
  const session = makeSession([
    {
      id: "e1",
      ejercicioId: "ex-1",
      nombre: "Press banca",
      orden: 1,
      seriesObjetivo: 3,
      repeticionesMinimasObjetivo: 8,
      repeticionesMaximasObjetivo: 10,
      rirObjetivoMinimo: 2,
      rirObjetivoMaximo: 3,
      descansoObjetivoSegundos: 90,
      notas: null,
      omitido: false,
      series: [],
    },
  ]);

  const summary = buildTrainingCompletionSummary(session);
  assert.equal(summary.kind, "empty");
  assert.equal(summary.registeredSets, 0);
  assert.equal(summary.pendingSets, 3);
  assert.equal(summary.sheetTitle, "¿Finalizar sin series registradas?");
  assert.equal(summary.confirmLabel, "Finalizar sin series");
});

test("formatSetPositionLabel shows Serie extra N when set exceeds target", () => {
  assert.equal(formatSetPositionLabel(2, 3), "Serie 2 de 3");
  assert.equal(formatSetPositionLabel(3, 3), "Serie 3 de 3");
  assert.equal(formatSetPositionLabel(4, 3), "Serie extra 4");
});
