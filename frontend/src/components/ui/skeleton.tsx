import { cn } from "@/lib/class-names";

export type SkeletonRadius = "sm" | "md" | "lg" | "full";

type SkeletonProps = {
  className?: string;
  label?: string;
  rounded?: SkeletonRadius;
};

const radiusClasses: Record<SkeletonRadius, string> = {
  sm: "rounded-control-sm",
  md: "rounded-control",
  lg: "rounded-card",
  full: "rounded-full",
};

export function Skeleton({
  className,
  label,
  rounded = "md",
}: SkeletonProps) {
  return (
    <div
      aria-hidden={label ? undefined : "true"}
      aria-label={label}
      className={cn(
        "ds-skeleton-pulse bg-surface-active",
        radiusClasses[rounded],
        className,
      )}
      role={label ? "status" : undefined}
    />
  );
}
