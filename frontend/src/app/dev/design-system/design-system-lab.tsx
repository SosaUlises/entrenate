"use client";

import { ArrowRight, Check, Dumbbell, Plus, SlidersHorizontal, Trash2 } from "lucide-react";
import { useState, type ReactNode } from "react";
import { Alert } from "@/components/ui/alert";
import { BottomSheet } from "@/components/ui/bottom-sheet";
import { Button } from "@/components/ui/button";
import { Chip } from "@/components/ui/chip";
import { FormField } from "@/components/ui/form-field";
import { Input } from "@/components/ui/input";
import { PasswordInput } from "@/components/ui/password-input";
import { SegmentedControl } from "@/components/ui/segmented-control";
import { Skeleton } from "@/components/ui/skeleton";
import { Spinner } from "@/components/ui/spinner";
import { CoachVoiceLabSection } from "./coach-voice-lab";

type ColorSwatch = {
  hex: string;
  name: string;
  role: string;
  token: string;
};

const surfaceTokens: ColorSwatch[] = [
  { hex: "#101113", name: "Obsidiana", role: "Lienzo principal", token: "--background" },
  { hex: "#191B1E", name: "Surface", role: "Agrupación pasiva", token: "--surface" },
  { hex: "#202226", name: "Grafito", role: "Cards y overlays", token: "--surface-elevated" },
  { hex: "#26292D", name: "Interactive", role: "Inputs y controles", token: "--surface-interactive" },
  { hex: "#30343A", name: "Active", role: "Selección activa", token: "--surface-active" },
];

const brandAndTextTokens: ColorSwatch[] = [
  { hex: "#F3F1EB", name: "Cerámica / Primary", role: "CTA, ojos y texto", token: "--primary" },
  { hex: "#101113", name: "Primary Foreground", role: "Contenido sobre CTA", token: "--primary-foreground" },
  { hex: "#CBC9C3", name: "Primary Pressed", role: "CTA presionado", token: "--primary-pressed" },
  { hex: "#FF8055", name: "Thermal Accent", role: "Señal, foco y escucha", token: "--thermal-accent" },
  { hex: "#B4BBC3", name: "Text Secondary", role: "Texto secundario", token: "--text-secondary" },
  { hex: "#929DA8", name: "Titanium", role: "Metadatos e inactivo", token: "--text-muted" },
  { hex: "#383C42", name: "Border", role: "Separación discreta", token: "--border" },
  { hex: "#555B63", name: "Border Strong", role: "Borde de controles", token: "--border-strong" },
  { hex: "#707680", name: "Border Control", role: "Borde de campos editables", token: "--border-control" },
];

const semanticTokens: ColorSwatch[] = [
  { hex: "#62C98A", name: "Success", role: "Éxito / mejora real", token: "--success" },
  { hex: "#E8B95B", name: "Warning", role: "Atención", token: "--warning" },
  { hex: "#F07178", name: "Error", role: "Error / destructivo", token: "--error" },
  { hex: "#82AFC5", name: "Info", role: "Información neutral", token: "--info" },
];

const radiusTokens = [
  { className: "rounded-control-sm", label: "small · 8 px", usage: "Controles compactos" },
  { className: "rounded-control", label: "medium · 12 px", usage: "Botones e inputs" },
  { className: "rounded-card", label: "large · 16 px", usage: "Grupos y cards" },
  { className: "rounded-container", label: "container · 20 px", usage: "Compositor y nav" },
  { className: "rounded-overlay", label: "overlay · 24 px", usage: "Sheets y modales" },
  { className: "rounded-full", label: "full · 9999 px", usage: "Chips y círculos" },
];

const motionTokens = [
  { name: "instant", value: "80 ms", usage: "Feedback inmediato" },
  { name: "fast", value: "120 ms", usage: "Presión y microcambios" },
  { name: "standard", value: "180 ms", usage: "Controles y estados" },
  { name: "transition", value: "240 ms", usage: "Navegación y overlays" },
  { name: "expressive", value: "320 ms", usage: "Morph y transición Coach" },
  { name: "gesture", value: "650 ms", usage: "Gestos breves del Coach" },
  { name: "celebration", value: "1000 ms", usage: "Celebración respaldada" },
];

const muscleFilterOptions = ["Pecho", "Espalda", "Piernas", "Hombros", "Brazos"] as const;
const suggestionOptions = [
  "¿Cómo vengo en press banca?",
  "Ajustá la sesión a 40 min",
  "Resumen de mi última semana",
] as const;

type PeriodOption = "4w" | "12w" | "all";
type ModeOption = "guided" | "free";

export function DesignSystemLab() {
  const [selectedMuscles, setSelectedMuscles] = useState<string[]>(["Pecho", "Espalda"]);
  const [lastSuggestion, setLastSuggestion] = useState<string | null>(null);
  const [period, setPeriod] = useState<PeriodOption>("12w");
  const [trainingMode, setTrainingMode] = useState<ModeOption>("guided");
  const [routineName, setRoutineName] = useState("Torso / Pierna 4 días");
  const [invalidWeight, setInvalidWeight] = useState("1050");
  const [demoPassword, setDemoPassword] = useState("Fuerza2026");
  const [isLoadingDemo, setIsLoadingDemo] = useState(false);
  const [isSheetOpen, setIsSheetOpen] = useState(false);
  const [selectedSheetOption, setSelectedSheetOption] = useState("Press banca plano");

  function toggleMuscle(muscle: string) {
    setSelectedMuscles((current) =>
      current.includes(muscle)
        ? current.filter((item) => item !== muscle)
        : [...current, muscle],
    );
  }

  return (
    <main className="min-h-dvh w-full bg-background text-text-primary">
      <div className="mx-auto flex w-full max-w-3xl flex-col gap-10 px-5 pt-[max(2rem,env(safe-area-inset-top))] pb-[max(4rem,env(safe-area-inset-bottom))] sm:px-8">
        <header className="border-b border-border pb-6">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <span className="inline-flex min-h-7 items-center rounded-full border border-border-strong bg-surface-elevated px-3 text-[0.8125rem] font-medium text-text-secondary">
              Solo desarrollo · Fase 01.A + 01.B
            </span>
            <span className="text-[0.8125rem] font-medium text-text-muted">
              Datos estáticos · Sin APIs
            </span>
          </div>
          <h1 className="mt-4 font-brand text-[2rem] font-bold leading-[1.15] text-text-primary sm:text-[2.5rem] sm:leading-[1.1]">
            Inteligencia en movimiento
          </h1>
          <p className="mt-2 max-w-xl text-[0.9375rem] leading-6 text-text-secondary">
            Laboratorio interno de fundamentos y primitivas compartidas reales de Entrenate.
          </p>
        </header>

        {/* 1. Palette & Semantic Tokens */}
        <LabSection
          description="Paleta Obsidiana, Grafito, Cerámica, Térmico, Titanio y semánticos definidos en globals.css."
          id="palette"
          title="Paleta y tokens semánticos"
        >
          <div className="space-y-6">
            <SwatchGroup label="Superficies" swatches={surfaceTokens} />
            <SwatchGroup label="Marca, texto y bordes" swatches={brandAndTextTokens} />
            <SwatchGroup label="Estados semánticos" swatches={semanticTokens} />
          </div>
        </LabSection>

        {/* 2. Typography */}
        <LabSection
          description="Space Grotesk (600, 700) para identidad, métricas y temporizadores; Manrope (400–700) para conversación, controles y lectura."
          id="typography"
          title="Escala tipográfica"
        >
          <div className="divide-y divide-border rounded-card border border-border bg-surface px-4">
            <TypeRow meta="Temporizador · Space Grotesk 64 px / 700 · tabular">
              <p className="font-brand text-[4rem] font-bold leading-[1.05] tabular-data text-text-primary">
                01:45
              </p>
            </TypeRow>
            <TypeRow meta="Métrica protagonista · Space Grotesk 48 px / 700 · es-AR">
              <p className="font-brand text-[3rem] font-bold leading-[1.1] tabular-data text-text-primary">
                102,5 <span className="font-sans text-base font-semibold text-text-secondary">kg</span>
              </p>
            </TypeRow>
            <TypeRow meta="Métrica operativa · Space Grotesk 32 px / 700">
              <p className="font-brand text-[2rem] font-bold leading-[1.15] tabular-data text-text-primary">
                8.450 <span className="font-sans text-sm font-semibold text-text-secondary">kg volumen</span>
              </p>
            </TypeRow>
            <TypeRow meta="Hero · Space Grotesk 32 px / 700">
              <p className="font-brand text-[2rem] font-bold leading-[1.15] text-text-primary">
                Listo para entrenar hoy
              </p>
            </TypeRow>
            <TypeRow meta="Título de página · Space Grotesk 28 px / 600">
              <p className="font-brand text-[1.75rem] font-semibold leading-[1.2] text-text-primary">
                Mi actividad
              </p>
            </TypeRow>
            <TypeRow meta="Título de sección · Space Grotesk 22 px / 600">
              <p className="font-brand text-[1.375rem] font-semibold leading-[1.3] text-text-primary">
                Progresión de fuerza
              </p>
            </TypeRow>
            <TypeRow meta="Título de componente · Manrope 18 px / 700">
              <p className="text-[1.125rem] font-bold leading-6 text-text-primary">
                Press banca con barra
              </p>
            </TypeRow>
            <TypeRow meta="Conversación · Manrope 16 px / 500 · interlineado 1.6">
              <p className="text-base font-medium leading-[1.6] text-text-primary">
                Mantuviste 100 kg en las tres series con RIR 2. Si hoy te sentís sólido, podés probar 102,5 kg en la primera serie efectiva.
              </p>
            </TypeRow>
            <TypeRow meta="Cuerpo · Manrope 15 px / 400">
              <p className="text-[0.9375rem] leading-6 text-text-secondary">
                Texto operativo de lectura rápida entre series, pensado para móvil con contraste alto y sin adornos innecesarios.
              </p>
            </TypeRow>
            <TypeRow meta="Labels 14 px / 600 · Metadatos 13 px / 500 · Navegación 13 px / 600">
              <div className="flex flex-wrap items-center gap-4">
                <span className="text-sm font-semibold text-text-primary">Peso objetivo</span>
                <span className="text-[0.8125rem] font-medium text-text-muted">Actualizado hace 2 días</span>
                <span className="text-[0.8125rem] font-semibold text-text-primary">Entrenar · Coach · Mi actividad</span>
              </div>
            </TypeRow>
          </div>
        </LabSection>

        {/* 3. Geometry, surfaces & motion */}
        <LabSection
          description="Precisión orgánica: radios 8/12/16/20/24 px, profundidad tonal sin tarjetas anidadas y tokens de motion."
          id="geometry"
          title="Geometría, superficies y motion"
        >
          <div className="grid grid-cols-2 gap-3 sm:grid-cols-3">
            {radiusTokens.map((item) => (
              <div
                className="flex flex-col gap-2 rounded-card border border-border bg-surface p-3"
                key={item.label}
              >
                <div
                  className={`h-12 w-full border border-border-strong bg-surface-elevated ${item.className}`}
                />
                <p className="text-sm font-semibold text-text-primary">{item.label}</p>
                <p className="text-[0.8125rem] text-text-muted">{item.usage}</p>
              </div>
            ))}
          </div>

          <div className="mt-5 grid gap-3 sm:grid-cols-3">
            <div className="rounded-card border border-border bg-surface p-4">
              <p className="text-sm font-semibold text-text-primary">Surface</p>
              <p className="mt-1 text-[0.8125rem] text-text-secondary">Agrupación pasiva plana sin sombra.</p>
            </div>
            <div className="rounded-card border border-border bg-surface-elevated p-4">
              <p className="text-sm font-semibold text-text-primary">Surface Elevated</p>
              <p className="mt-1 text-[0.8125rem] text-text-secondary">Tarjetas funcionales y propuestas.</p>
            </div>
            <div className="rounded-overlay border border-border bg-surface-elevated p-4 shadow-elevated">
              <p className="text-sm font-semibold text-text-primary">Overlay real</p>
              <p className="mt-1 text-[0.8125rem] text-text-secondary">Sombra reservada a capas superpuestas.</p>
            </div>
          </div>

          <div className="mt-5 overflow-x-auto rounded-card border border-border bg-surface">
            <table className="w-full min-w-[20rem] text-left text-sm">
              <thead className="border-b border-border text-[0.8125rem] text-text-muted">
                <tr>
                  <th className="px-4 py-2.5 font-semibold">Token</th>
                  <th className="px-4 py-2.5 font-semibold">Duración</th>
                  <th className="px-4 py-2.5 font-semibold">Uso</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border/70">
                {motionTokens.map((item) => (
                  <tr key={item.name}>
                    <td className="px-4 py-2.5 font-medium text-text-primary">--motion-{item.name}</td>
                    <td className="px-4 py-2.5 tabular-data text-thermal-accent">{item.value}</td>
                    <td className="px-4 py-2.5 text-text-secondary">{item.usage}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </LabSection>

        {/* 4. Buttons */}
        <LabSection
          description="Primary cerámica sólida con contenido obsidiana; tamaños 44, 48, 56 y 64 px; escala de presión 0,98."
          id="buttons"
          title="Botones y estados"
        >
          <div className="space-y-6">
            <div>
              <p className="mb-3 text-[0.8125rem] font-semibold text-text-muted">Variantes</p>
              <div className="flex flex-wrap gap-3">
                <Button variant="primary">
                  <Check aria-hidden="true" />
                  Confirmar serie
                </Button>
                <Button variant="secondary">
                  <SlidersHorizontal aria-hidden="true" className="text-thermal-accent" />
                  Ajustar sesión
                </Button>
                <Button variant="outline">
                  Ver detalle
                  <ArrowRight aria-hidden="true" />
                </Button>
                <Button variant="ghost">Omitir por ahora</Button>
                <Button variant="destructive">
                  <Trash2 aria-hidden="true" />
                  Cancelar sesión
                </Button>
              </div>
            </div>

            <div>
              <p className="mb-3 text-[0.8125rem] font-semibold text-text-muted">Tamaños (44 / 48 / 56 / 64 px)</p>
              <div className="flex flex-wrap items-center gap-3">
                <Button size="sm" variant="primary">sm · 44px</Button>
                <Button size="md" variant="primary">md · 48px</Button>
                <Button size="lg" variant="primary">lg · 56px</Button>
                <Button size="xl" variant="primary">
                  <Dumbbell aria-hidden="true" />
                  xl · 64px
                </Button>
              </div>
            </div>

            <div>
              <p className="mb-3 text-[0.8125rem] font-semibold text-text-muted">Estados (loading, disabled, fullWidth)</p>
              <div className="flex flex-wrap items-center gap-3">
                <Button
                  isLoading={isLoadingDemo}
                  onClick={() => setIsLoadingDemo((value) => !value)}
                  variant="primary"
                >
                  {isLoadingDemo ? "Guardando..." : "Simular carga"}
                </Button>
                <Button disabled variant="primary">Deshabilitado</Button>
                <Button disabled variant="secondary">Secundario inactivo</Button>
              </div>
              <div className="mt-3 max-w-sm">
                <Button fullWidth size="lg" variant="primary">
                  <Plus aria-hidden="true" />
                  Acción principal de ancho completo
                </Button>
              </div>
            </div>
          </div>
        </LabSection>

        {/* 5. Inputs & PasswordInput */}
        <LabSection
          description="Altura 52 px, texto 16 px, superficie Interactive, foco térmico visible y controles auxiliares >= 44 px."
          id="inputs"
          title="Inputs, FormField y PasswordInput"
        >
          <div className="grid max-w-md gap-5">
            <FormField
              description="Usá un nombre corto para identificar tu rutina en el gimnasio."
              id="lab-routine-name"
              label="Nombre de rutina"
            >
              <Input
                id="lab-routine-name"
                onChange={(event) => setRoutineName(event.target.value)}
                placeholder="Ej: Push / Pull / Legs"
                value={routineName}
              />
            </FormField>

            <FormField
              error="Ingresá un peso entre 0 y 1000 kg."
              id="lab-weight-error"
              label="Carga objetivo (error)"
            >
              <Input
                aria-invalid="true"
                hasError
                id="lab-weight-error"
                inputMode="decimal"
                onChange={(event) => setInvalidWeight(event.target.value)}
                value={invalidWeight}
              />
            </FormField>

            <FormField id="lab-password" label="Contraseña (toggle 44 px)">
              <PasswordInput
                id="lab-password"
                onChange={(event) => setDemoPassword(event.target.value)}
                value={demoPassword}
              />
            </FormField>

            <div className="grid gap-4 sm:grid-cols-2">
              <FormField id="lab-disabled" label="Deshabilitado">
                <Input disabled id="lab-disabled" value="No editable" />
              </FormField>
              <FormField id="lab-readonly" label="Solo lectura">
                <Input id="lab-readonly" readOnly value="Press banca · 4×8" />
              </FormField>
            </div>
          </div>
        </LabSection>

        {/* 6. Chips & Selectors */}
        <LabSection
          description="Chips multiselección cerámicos con check y sugerencias conversacionales con borde."
          id="chips"
          title="Chips y selectores"
        >
          <div className="space-y-5">
            <div>
              <p className="mb-2.5 text-[0.8125rem] font-semibold text-text-muted">
                Multiselección ({selectedMuscles.length} seleccionados)
              </p>
              <div className="flex flex-wrap gap-2">
                {muscleFilterOptions.map((muscle) => (
                  <Chip
                    key={muscle}
                    onClick={() => toggleMuscle(muscle)}
                    selected={selectedMuscles.includes(muscle)}
                  >
                    {muscle}
                  </Chip>
                ))}
                <Chip disabled>Bloqueado</Chip>
              </div>
            </div>

            <div>
              <p className="mb-2.5 text-[0.8125rem] font-semibold text-text-muted">
                Sugerencias conversacionales
              </p>
              <div className="flex flex-wrap gap-2">
                {suggestionOptions.map((suggestion) => (
                  <Chip
                    key={suggestion}
                    onClick={() => setLastSuggestion(suggestion)}
                    variant="suggestion"
                  >
                    {suggestion}
                  </Chip>
                ))}
              </div>
              {lastSuggestion ? (
                <p className="mt-2 text-[0.8125rem] text-text-secondary" role="status">
                  Consulta seleccionada: <span className="font-semibold text-text-primary">{lastSuggestion}</span>
                </p>
              ) : null}
            </div>
          </div>
        </LabSection>

        {/* 7. SegmentedControl */}
        <LabSection
          description="Control segmentado con contraste, marca térmica inferior y navegación por flechas de teclado."
          id="segmented"
          title="SegmentedControl"
        >
          <div className="flex flex-col items-start gap-4">
            <SegmentedControl<PeriodOption>
              ariaLabel="Período de análisis"
              onChange={setPeriod}
              options={[
                { label: "4 semanas", value: "4w" },
                { label: "12 semanas", value: "12w" },
                { label: "Todo", value: "all" },
              ]}
              value={period}
            />
            <div className="w-full max-w-sm">
              <SegmentedControl<ModeOption>
                ariaLabel="Modo de registro"
                fullWidth
                onChange={setTrainingMode}
                options={[
                  { label: "Guiado", value: "guided" },
                  { label: "Carga libre", value: "free" },
                ]}
                value={trainingMode}
              />
            </div>
            <p className="text-[0.8125rem] text-text-secondary" role="status">
              Estado actual: <span className="font-semibold text-text-primary">{period}</span> ·{" "}
              <span className="font-semibold text-text-primary">{trainingMode}</span>
            </p>
          </div>
        </LabSection>

        {/* 8. BottomSheet */}
        <LabSection
          description="Overlay en Grafito radio 24 px con foco inicial, cierre por Escape/backdrop, scroll interno, safe area y retorno de foco."
          id="bottom-sheet"
          title="BottomSheet"
        >
          <div className="flex flex-wrap items-center gap-3">
            <Button onClick={() => setIsSheetOpen(true)} variant="secondary">
              Abrir BottomSheet de prueba
            </Button>
            <span className="text-sm text-text-secondary">
              Seleccionado: <strong className="font-semibold text-text-primary">{selectedSheetOption}</strong>
            </span>
          </div>

          <BottomSheet
            description="Ejemplo estático con scroll interno, botones accesibles y retorno de foco al cerrar."
            footer={
              <div className="flex gap-3">
                <Button className="flex-1" onClick={() => setIsSheetOpen(false)} variant="outline">
                  Cancelar
                </Button>
                <Button className="flex-1" onClick={() => setIsSheetOpen(false)} variant="primary">
                  Confirmar
                </Button>
              </div>
            }
            onClose={() => setIsSheetOpen(false)}
            open={isSheetOpen}
            title="Elegir ejercicio de muestra"
          >
            <div className="space-y-2">
              {[
                "Press banca plano",
                "Sentadilla con barra",
                "Peso muerto rumano",
                "Remo con barra",
                "Press militar con mancuernas",
                "Dominadas pronas",
                "Prensa de piernas",
                "Curl con barra EZ",
              ].map((exercise) => {
                const active = exercise === selectedSheetOption;
                return (
                  <button
                    aria-pressed={active}
                    className={`flex min-h-12 w-full items-center justify-between rounded-control border px-4 text-left text-sm font-semibold transition-colors duration-[var(--motion-standard)] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus ${
                      active
                        ? "border-primary bg-surface-active text-text-primary"
                        : "border-border bg-surface-interactive text-text-secondary hover:border-border-strong hover:text-text-primary"
                    }`}
                    key={exercise}
                    onClick={() => setSelectedSheetOption(exercise)}
                    type="button"
                  >
                    <span>{exercise}</span>
                    {active ? <Check aria-hidden="true" className="text-thermal-accent" size={18} /> : null}
                  </button>
                );
              })}
            </div>
          </BottomSheet>
        </LabSection>

        {/* 9. Skeleton & Spinner */}
        <LabSection
          description="Pulso sutil sin shimmer luminoso, respetando prefers-reduced-motion."
          id="skeleton"
          title="Skeleton y Spinner"
        >
          <div className="grid gap-4 sm:grid-cols-2">
            <div
              aria-label="Ejemplo de carga de tarjeta"
              className="space-y-3 rounded-card border border-border bg-surface-elevated p-4"
              role="status"
            >
              <Skeleton className="h-4 w-28" rounded="sm" />
              <Skeleton className="h-8 w-44" rounded="md" />
              <div className="space-y-2 pt-1">
                <Skeleton className="h-3.5 w-full" rounded="sm" />
                <Skeleton className="h-3.5 w-4/5" rounded="sm" />
              </div>
              <Skeleton className="h-12 w-full" rounded="md" />
            </div>

            <div className="flex flex-col justify-between gap-4 rounded-card border border-border bg-surface p-4">
              <div className="flex items-center gap-3">
                <Skeleton className="size-12 shrink-0" rounded="full" />
                <div className="flex-1 space-y-2">
                  <Skeleton className="h-4 w-32" rounded="sm" />
                  <Skeleton className="h-3.5 w-24" rounded="sm" />
                </div>
              </div>
              <div className="flex items-center gap-3 border-t border-border pt-3 text-sm text-text-secondary">
                <Spinner className="size-5 text-primary" label="Cargando muestra" />
                <span>Spinner accesible sobre Obsidiana</span>
              </div>
            </div>
          </div>
        </LabSection>

        {/* 10. Semantic Alerts */}
        <LabSection
          description="Estados semánticos con icono + texto, nunca dependientes solo del color."
          id="alerts"
          title="Alertas semánticas"
        >
          <div className="space-y-3">
            <Alert title="Información contextual" variant="info">
              Tu última sesión de torso se registró hace 3 días.
            </Alert>
            <Alert title="Serie confirmada" variant="success">
              Guardamos 102,5 kg × 8 repeticiones (RIR 2) en el registro real.
            </Alert>
            <Alert title="Propuesta desactualizada" variant="warning">
              La sesión cambió desde que se preparó el ajuste. Volvé a revisarlo antes de confirmar.
            </Alert>
            <Alert title="No pudimos guardar el cambio" variant="error">
              Revisá tu conexión e intentá nuevamente. Tus valores ingresados se conservaron.
            </Alert>
          </div>
        </LabSection>

        {/* 11. Coach Identity & Voice UI (Fase 01.B) */}
        <CoachVoiceLabSection />
      </div>
    </main>
  );
}

function LabSection({
  children,
  description,
  id,
  title,
}: {
  children: ReactNode;
  description: string;
  id: string;
  title: string;
}) {
  return (
    <section aria-labelledby={`lab-${id}`} className="space-y-4">
      <div>
        <h2
          className="font-brand text-[1.375rem] font-semibold leading-[1.3] text-text-primary"
          id={`lab-${id}`}
        >
          {title}
        </h2>
        <p className="mt-1 text-sm leading-6 text-text-secondary">{description}</p>
      </div>
      {children}
    </section>
  );
}

function SwatchGroup({
  label,
  swatches,
}: {
  label: string;
  swatches: ColorSwatch[];
}) {
  return (
    <div>
      <p className="mb-2.5 text-[0.8125rem] font-semibold text-text-muted">{label}</p>
      <div className="grid grid-cols-2 gap-2.5 sm:grid-cols-4">
        {swatches.map((swatch) => (
          <div
            className="flex flex-col overflow-hidden rounded-control border border-border bg-surface"
            key={swatch.token}
          >
            <div
              className="h-12 w-full border-b border-border"
              style={{ backgroundColor: `var(${swatch.token})` }}
            />
            <div className="p-2.5">
              <p className="truncate text-[0.8125rem] font-semibold text-text-primary">
                {swatch.name}
              </p>
              <p className="mt-0.5 tabular-data text-[0.8125rem] text-text-secondary">
                {swatch.hex}
              </p>
              <p className="mt-0.5 truncate text-[0.8125rem] text-text-muted">
                {swatch.role}
              </p>
            </div>
          </div>
        ))}
      </div>
    </div>
  );
}

function TypeRow({
  children,
  meta,
}: {
  children: ReactNode;
  meta: string;
}) {
  return (
    <div className="py-4">
      <p className="mb-1.5 text-[0.8125rem] font-medium text-text-muted">{meta}</p>
      {children}
    </div>
  );
}
