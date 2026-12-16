import Link from "next/link";

export function Marca({ href = "/", className = "" }: { href?: string; className?: string }) {
  return (
    <Link href={href} className={`inline-flex items-center gap-2 font-semibold tracking-tight text-stone-900 ${className}`}>
      <span className="grid size-8 place-items-center rounded-lg bg-marca-700 text-white" aria-hidden="true">
        <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
          <rect x="3" y="4" width="18" height="17" rx="2" />
          <path d="M3 9h18M8 2v4M16 2v4M9 15l2 2 4-4" />
        </svg>
      </span>
      AgendaFlow
    </Link>
  );
}
