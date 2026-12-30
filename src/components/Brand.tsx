export function BrandMark({ size = 34 }: { size?: number }) {
  return (
    <span className="brand-mark" style={{ width: size, height: size }} aria-hidden="true">
      <svg viewBox="0 0 24 24" width={size * 0.62} height={size * 0.62}>
        <path d="M19.4 8.1A8.3 8.3 0 1 0 20 13.7" fill="none" stroke="currentColor" strokeWidth="2.3" strokeLinecap="round" />
        <path d="M19.9 3.9v4.6h-4.6" fill="none" stroke="currentColor" strokeWidth="2.3" strokeLinecap="round" strokeLinejoin="round" />
        <path d="M10.2 8.6 15.7 12l-5.5 3.4z" fill="currentColor" />
      </svg>
    </span>
  );
}

export function Brand({ compact = false }: { compact?: boolean }) {
  return (
    <a href="#top" className="brand" aria-label="Rewynd home">
      <BrandMark size={34} />
      {!compact && (
        <span className="brand-word">
          REWYND<span className="brand-dot">.</span>
        </span>
      )}
    </a>
  );
}
