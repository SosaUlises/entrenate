import assert from "node:assert/strict";
import test from "node:test";
import * as sessionTime from "../active-session-time.ts";
import * as trainingValidation from "../training-set-validation.ts";

const baseSet = {
  id: "set-1",
  numeroSerie: 1,
  peso: 70,
  repeticiones: 8,
  rir: 2,
  completada: true,
  fechaHoraRegistro: "2026-12-08T10:00:00Z",
};

test("buildInitialSetDraft never preselects RIR for new sets while preserving editable previous values", () => {
  assert.deepEqual(trainingValidation.buildInitialSetDraft(null, null), {
    weight: "",
    reps: "",
    rir: "",
  });

  assert.deepEqual(trainingValidation.buildInitialSetDraft(null, baseSet), {
    weight: "70",
    reps: "8",
    rir: "",
  });
});

test("buildInitialSetDraft preserves RIR 0 vs null accurately when editing a saved set", () => {
  assert.deepEqual(
    trainingValidation.buildInitialSetDraft({ ...baseSet, rir: null }, null),
    { weight: "70", reps: "8", rir: "" },
  );

  assert.deepEqual(
    trainingValidation.buildInitialSetDraft({ ...baseSet, rir: 0 }, null),
    { weight: "70", reps: "8", rir: "0" },
  );
});

test("validateTrainingSetDraft accepts valid weight/reps with optional null RIR and decimal comma", () => {
  assert.deepEqual(
    trainingValidation.validateTrainingSetDraft({
      weight: "62,5",
      reps: "10",
      rir: "",
    }),
    { ok: true, input: { peso: 62.5, repeticiones: 10, rir: null } },
  );

  assert.deepEqual(
    trainingValidation.validateTrainingSetDraft({
      weight: "0",
      reps: "12",
      rir: "0",
    }),
    { ok: true, input: { peso: 0, repeticiones: 12, rir: 0 } },
  );

  assert.deepEqual(
    trainingValidation.validateTrainingSetDraft({
      weight: "100.25",
      reps: "6",
      rir: "5",
    }),
    { ok: true, input: { peso: 100.25, repeticiones: 6, rir: 5 } },
  );
});

test("validateTrainingSetDraft rejects invalid weight, reps, and out-of-range RIR", () => {
  const badWeight = trainingValidation.validateTrainingSetDraft({
    weight: "62.125",
    reps: "8",
    rir: "",
  });
  assert.equal(badWeight.ok, false);
  assert.equal(badWeight.field, "weight");

  const badReps = trainingValidation.validateTrainingSetDraft({
    weight: "60",
    reps: "0",
    rir: "",
  });
  assert.equal(badReps.ok, false);
  assert.equal(badReps.field, "reps");

  const badRir = trainingValidation.validateTrainingSetDraft({
    weight: "60",
    reps: "8",
    rir: "6",
  });
  assert.equal(badRir.ok, false);
  assert.equal(badRir.field, "rir");
});

test("isSetDraftDirty tracks edits cleanly against editable initial values", () => {
  const initial = trainingValidation.buildInitialSetDraft(null, baseSet);
  assert.equal(trainingValidation.isSetDraftDirty({ ...initial }, initial), false);
  assert.equal(
    trainingValidation.isSetDraftDirty({ ...initial, weight: "72.5" }, initial),
    true,
  );
  assert.equal(
    trainingValidation.isSetDraftDirty({ ...initial, rir: "2" }, initial),
    true,
  );
});

test("classifyExerciseHistoryResult distinguishes absence of prior records from unavailable data", () => {
  assert.deepEqual(
    trainingValidation.classifyExerciseHistoryResult({ status: "error" }, "sess-current"),
    { status: "unavailable" },
  );

  assert.deepEqual(
    trainingValidation.classifyExerciseHistoryResult({ status: "not-found" }, "sess-current"),
    { status: "empty" },
  );

  assert.deepEqual(
    trainingValidation.classifyExerciseHistoryResult(
      {
        status: "ready",
        progress: {
          exerciseId: "ex-1",
          nombre: "Press banca con barra",
          entrenamientos: [
            {
              sessionId: "sess-current",
              fecha: "2026-12-08",
              horaInicio: "2026-12-08T10:00:00Z",
              series: [baseSet],
              volumenTotal: 560,
              mejorSerie: { numeroSerie: 1, peso: 70, repeticiones: 8, rir: 2 },
              e1RmEstimado: 88.6,
            },
          ],
          resumen: {
            primerE1Rm: 88.6,
            ultimoE1Rm: 88.6,
            mejorE1Rm: 88.6,
            cambioAbsoluto: 0,
            cambioPorcentual: 0,
          },
        },
      },
      "sess-current",
    ),
    { status: "empty" },
  );

  const ready = trainingValidation.classifyExerciseHistoryResult(
    {
      status: "ready",
      progress: {
        exerciseId: "ex-1",
        nombre: "Press banca con barra",
        entrenamientos: [
          {
            sessionId: "sess-prev",
            fecha: "2026-12-01",
            horaInicio: "2026-12-01T10:00:00Z",
            series: [baseSet],
            volumenTotal: 560,
            mejorSerie: { numeroSerie: 1, peso: 70, repeticiones: 8, rir: 2 },
            e1RmEstimado: 88.6,
          },
        ],
        resumen: {
          primerE1Rm: 88.6,
          ultimoE1Rm: 88.6,
          mejorE1Rm: 88.6,
          cambioAbsoluto: 0,
          cambioPorcentual: 0,
        },
      },
    },
    "sess-current",
  );

  assert.equal(ready.status, "ready");
  assert.equal(ready.entries.length, 1);
  assert.equal(ready.entries[0].sessionId, "sess-prev");
});

test("stepWeightValue and stepRepsValue step cleanly and clamp within bounds", () => {
  assert.equal(trainingValidation.stepWeightValue("70", 2.5), "72.5");
  assert.equal(trainingValidation.stepWeightValue("70", -2.5), "67.5");
  assert.equal(trainingValidation.stepWeightValue("1", -2.5), "0");
  assert.equal(trainingValidation.stepWeightValue("", 2.5), "2.5");
  assert.equal(trainingValidation.stepWeightValue("999", 2.5), "1000");

  assert.equal(trainingValidation.stepRepsValue("9", 1), "10");
  assert.equal(trainingValidation.stepRepsValue("1", -1), "1");
  assert.equal(trainingValidation.stepRepsValue("", 1), "1");
  assert.equal(trainingValidation.stepRepsValue("200", 1), "200");
});

test("formatElapsedSessionTime formats MM:SS and H:MM:SS cleanly", () => {
  const start = "2026-12-08T18:00:00.000Z";
  assert.equal(
    sessionTime.formatElapsedSessionTime(start, Date.parse("2026-12-08T18:24:38.000Z")),
    "24:38",
  );
  assert.equal(
    sessionTime.formatElapsedSessionTime(start, Date.parse("2026-12-08T19:05:09.000Z")),
    "1:05:09",
  );
  assert.equal(sessionTime.formatElapsedSessionTime("invalid"), "00:00");
});
