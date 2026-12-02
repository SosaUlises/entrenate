import Image from "next/image";
import { cn } from "@/lib/class-names";

type BrandMarkSize = "header" | "default" | "prominent";

type BrandMarkProps = {
  prominent?: boolean;
  size?: BrandMarkSize;
};

const BRAND_MARK_STYLES: Record<BrandMarkSize, { className: string; sizes: string }> = {
  header: {
    className: "w-[144px] sm:w-[148px]",
    sizes: "(min-width: 640px) 148px, 144px",
  },
  default: {
    className: "w-[256px] sm:w-[288px]",
    sizes: "(min-width: 640px) 288px, 256px",
  },
  prominent: {
    className: "w-[320px] sm:w-[352px]",
    sizes: "(min-width: 640px) 352px, 320px",
  },
};

export function BrandMark({ prominent = false, size }: BrandMarkProps) {
  const resolvedSize: BrandMarkSize = size ?? (prominent ? "prominent" : "default");
  const { className, sizes } = BRAND_MARK_STYLES[resolvedSize];

  return (
    <Image
      alt="Entrenate"
      className={cn("h-auto object-contain", className)}
      height={724}
      priority
      quality={75}
      sizes={sizes}
      src="/brand/entrenate-wordmark-master.png"
      width={2172}
    />
  );
}
