import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { DesignSystemLab } from "./design-system-lab";

export const dynamic = "force-dynamic";

export const metadata: Metadata = {
  title: "Design System Lab — Entrenate",
  robots: {
    follow: false,
    index: false,
  },
};

export default function DesignSystemLabPage() {
  if (process.env.NODE_ENV !== "development") {
    notFound();
  }

  return <DesignSystemLab />;
}
