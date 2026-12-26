import { AlertCircle, CheckCircle2, Info, Loader2, X } from "lucide-react";
import { useEffect, useId, useRef, type ButtonHTMLAttributes, type ReactNode, type SelectHTMLAttributes, type InputHTMLAttributes, type TextareaHTMLAttributes } from "react";
import { Link } from "react-router-dom";
import { ApiError } from "../lib/api";
import type { Tone } from "../lib/format";

/* ---------------- buttons ---------------- */

type ButtonProps = ButtonHTMLAttributes<HTMLButtonElement> & {
  variant?: "primary" | "secondary" | "ghost" | "danger";
  size?: "sm" | "md";
  loading?: boolean;
  icon?: ReactNode;
};

const buttonStyles = {
  primary: "bg-brand text-white hover:bg-brand-600 shadow-[var(--shadow-card)]",
  secondary: "border border-line-2 bg-surface text-ink hover:bg-bg shadow-[var(--shadow-card)]",
  ghost: "text-ink-2 hover:bg-bg hover:text-ink",
  danger: "bg-bad text-white hover:bg-[#912018] shadow-[var(--shadow-card)]",
};

export function Button({ variant = "primary", size = "md", loading, icon, children, className = "", disabled, ...rest }: ButtonProps) {
  return (
    <button
      {...rest}
      disabled={disabled || loading}
      className={`inline-flex items-center justify-center gap-2 rounded-lg font-semibold transition-colors disabled:cursor-not-allowed disabled:opacity-55 ${
        size === "sm" ? "px-3 py-1.5 text-[13px]" : "px-4 py-2.5 text-[14px]"
      } ${buttonStyles[variant]} ${className}`}
    >
      {loading ? <Loader2 className="h-4 w-4 animate-spin" aria-hidden /> : icon}
      {children}
    </button>
  );
}

export function ButtonLink({ to, variant = "primary", size = "md", icon, children, className = "" }: { to: string; variant?: ButtonProps["variant"]; size?: "sm" | "md"; icon?: ReactNode; children: ReactNode; className?: string }) {
  return (
    <Link
      to={to}
      className={`inline-flex items-center justify-center gap-2 rounded-lg font-semibold transition-colors ${size === "sm" ? "px-3 py-1.5 text-[13px]" : "px-4 py-2.5 text-[14px]"} ${buttonStyles[variant]} ${className}`}
    >
      {icon}
      {children}
    </Link>
  );
}

/* ---------------- layout ---------------- */

export function PageHeader({ title, subtitle, actions, back }: { title: ReactNode; subtitle?: ReactNode; actions?: ReactNode; back?: { to: string; label: string } }) {
  return (
    <div className="mb-6">
      {back ? (
        <Link to={back.to} className="mb-2 inline-flex text-[13px] font-semibold text-ink-3 hover:text-ink">
          ← {back.label}
        </Link>
      ) : null}
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div className="min-w-0">
          <h1 className="text-[24px] font-bold tracking-[-0.02em] sm:text-[28px]">{title}</h1>
          {subtitle ? <div className="mt-1 text-[14px] text-ink-2">{subtitle}</div> : null}
        </div>
        {actions ? <div className="flex flex-wrap gap-2">{actions}</div> : null}
      </div>
    </div>
  );
}

export function Card({ title, actions, children, className = "", padded = true, id }: { title?: ReactNode; actions?: ReactNode; children: ReactNode; className?: string; padded?: boolean; id?: string }) {
  return (
    <section id={id} className={`rounded-xl border border-line bg-surface shadow-[var(--shadow-card)] ${className}`}>
      {title ? (
        <div className="flex flex-wrap items-center justify-between gap-3 border-b border-line px-5 py-3.5">
          <h2 className="text-[15px] font-semibold">{title}</h2>
          {actions}
        </div>
      ) : null}
      <div className={padded ? "p-5" : ""}>{children}</div>
    </section>
  );
}

export function Stat({ label, value, hint, tone }: { label: string; value: ReactNode; hint?: ReactNode; tone?: Tone }) {
  return (
    <div className="rounded-xl border border-line bg-surface p-5 shadow-[var(--shadow-card)]">
      <div className="text-[13px] font-medium text-ink-3">{label}</div>
      <div className={`mt-1.5 text-[26px] font-bold tracking-[-0.02em] tabular ${tone ? toneText[tone] : ""}`}>{value}</div>
      {hint ? <div className="mt-1 text-[13px] text-ink-3">{hint}</div> : null}
    </div>
  );
}

export function DefinitionList({ items, cols = 2 }: { items: [string, ReactNode][]; cols?: 1 | 2 | 3 }) {
  return (
    <dl className={`grid gap-x-6 gap-y-3 ${cols === 3 ? "sm:grid-cols-3" : cols === 2 ? "sm:grid-cols-2" : ""}`}>
      {items.map(([k, v]) => (
        <div key={k}>
          <dt className="text-[12px] font-medium uppercase tracking-[0.04em] text-ink-3">{k}</dt>
          <dd className="mt-0.5 text-[14px] font-medium">{v}</dd>
        </div>
      ))}
    </dl>
  );
}

/* ---------------- badges ---------------- */

const toneBadge: Record<Tone, string> = {
  neutral: "bg-[#f2f4f7] text-[#344054]",
  ok: "bg-ok-soft text-ok",
  warn: "bg-warn-soft text-warn",
  bad: "bg-bad-soft text-bad",
  info: "bg-info-soft text-info",
  violet: "bg-violet-soft text-violet",
  brand: "bg-brand-soft text-brand",
};
export const toneText: Record<Tone, string> = {
  neutral: "text-ink", ok: "text-ok", warn: "text-warn", bad: "text-bad", info: "text-info", violet: "text-violet", brand: "text-brand",
};

export function Badge({ tone = "neutral", children }: { tone?: Tone; children: ReactNode }) {
  return <span className={`inline-flex items-center gap-1 whitespace-nowrap rounded-full px-2.5 py-0.5 text-[12px] font-semibold ${toneBadge[tone]}`}>{children}</span>;
}

/* ---------------- forms ---------------- */

export function Field({ label, hint, error, children, htmlFor }: { label: string; hint?: ReactNode; error?: string; children: ReactNode; htmlFor?: string }) {
  const message = error ? <p className="mt-1 text-[12px] text-bad">{error}</p> : hint ? <p className="mt-1 text-[12px] text-ink-3">{hint}</p> : null;
  if (htmlFor)
    return (
      <div>
        <label htmlFor={htmlFor} className="mb-1.5 block text-[13px] font-semibold text-ink">{label}</label>
        {children}
        {message}
      </div>
    );
  // No id given: wrapping the control in its <label> associates the two for assistive technology.
  return (
    <div>
      <label className="block">
        <span className="mb-1.5 block text-[13px] font-semibold text-ink">{label}</span>
        {children}
      </label>
      {message}
    </div>
  );
}

export function TextInput({ label, hint, error, ...rest }: InputHTMLAttributes<HTMLInputElement> & { label: string; hint?: ReactNode; error?: string }) {
  const id = useId();
  return (
    <Field label={label} hint={hint} error={error} htmlFor={id}>
      <input id={id} className="input" aria-invalid={error ? true : undefined} {...rest} />
    </Field>
  );
}

export function TextArea({ label, hint, ...rest }: TextareaHTMLAttributes<HTMLTextAreaElement> & { label: string; hint?: ReactNode }) {
  const id = useId();
  return (
    <Field label={label} hint={hint} htmlFor={id}>
      <textarea id={id} className="input min-h-[88px]" {...rest} />
    </Field>
  );
}

export function SelectInput({ label, hint, children, ...rest }: SelectHTMLAttributes<HTMLSelectElement> & { label: string; hint?: ReactNode; children: ReactNode }) {
  const id = useId();
  return (
    <Field label={label} hint={hint} htmlFor={id}>
      <select id={id} className="input" {...rest}>
        {children}
      </select>
    </Field>
  );
}

/* ---------------- feedback ---------------- */

export function Spinner({ label = "Loading…" }: { label?: string }) {
  return (
    <div className="flex items-center gap-2 py-10 text-[14px] text-ink-3" role="status">
      <Loader2 className="h-4 w-4 animate-spin" aria-hidden />
      {label}
    </div>
  );
}

export function Alert({ tone = "info", title, children }: { tone?: "info" | "ok" | "warn" | "bad"; title?: ReactNode; children?: ReactNode }) {
  const Icon = tone === "ok" ? CheckCircle2 : tone === "info" ? Info : AlertCircle;
  const styles = { info: "border-info-soft bg-[#eff8ff] text-[#1849a9]", ok: "border-ok-soft bg-[#ecfdf3] text-ok", warn: "border-warn-soft bg-[#fffaeb] text-warn", bad: "border-bad-soft bg-[#fef3f2] text-bad" };
  return (
    <div role={tone === "bad" ? "alert" : "status"} className={`flex gap-3 rounded-lg border px-4 py-3 text-[14px] ${styles[tone]}`}>
      <Icon className="mt-0.5 h-4 w-4 shrink-0" aria-hidden />
      <div className="min-w-0">
        {title ? <div className="font-semibold">{title}</div> : null}
        {children ? <div className={title ? "mt-0.5" : ""}>{children}</div> : null}
      </div>
    </div>
  );
}

export function ErrorAlert({ error }: { error: unknown }) {
  if (!error) return null;
  const e = error instanceof ApiError ? error : null;
  const message = e?.message ?? (error instanceof Error ? error.message : "Something went wrong.");
  const extra = (e?.errors ?? []).filter((m) => m !== message);
  return (
    <Alert tone="bad" title={message}>
      {extra.length ? (
        <ul className="list-disc pl-4">
          {extra.map((m) => (
            <li key={m}>{m}</li>
          ))}
        </ul>
      ) : null}
    </Alert>
  );
}

export function EmptyState({ icon, title, children, action }: { icon?: ReactNode; title: string; children?: ReactNode; action?: ReactNode }) {
  return (
    <div className="flex flex-col items-center px-6 py-12 text-center">
      {icon ? <div className="mb-3 grid h-11 w-11 place-items-center rounded-full bg-brand-soft text-brand">{icon}</div> : null}
      <h3 className="text-[15px] font-semibold">{title}</h3>
      {children ? <p className="mt-1 max-w-sm text-[14px] text-ink-2">{children}</p> : null}
      {action ? <div className="mt-4">{action}</div> : null}
    </div>
  );
}

/* ---------------- table ---------------- */

export function Table({ head, children, minWidth = 640 }: { head: ReactNode[]; children: ReactNode; minWidth?: number }) {
  return (
    <div className="overflow-x-auto">
      <table className="w-full text-left text-[14px]" style={{ minWidth }}>
        <thead className="border-b border-line bg-[#f9fafb] text-[12px] font-medium text-ink-3">
          <tr>
            {head.map((h, i) => (
              <th key={i} className="whitespace-nowrap px-4 py-2.5 font-medium first:pl-5 last:pr-5">
                {h}
              </th>
            ))}
          </tr>
        </thead>
        <tbody className="divide-y divide-line">{children}</tbody>
      </table>
    </div>
  );
}

export const td = "px-4 py-3 first:pl-5 last:pr-5 align-middle";

/* ---------------- dialog ---------------- */

export function Dialog({ open, onClose, title, children, footer, wide }: { open: boolean; onClose: () => void; title: string; children: ReactNode; footer?: ReactNode; wide?: boolean }) {
  const ref = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    const d = ref.current;
    if (!d) return;
    if (open && !d.open) d.showModal();
    if (!open && d.open) d.close();
  }, [open]);
  return (
    <dialog
      ref={ref}
      onClose={onClose}
      onClick={(e) => e.target === ref.current && onClose()}
      className={`m-auto w-[calc(100%-2rem)] rounded-xl border border-line bg-surface p-0 text-ink shadow-[var(--shadow-pop)] backdrop:bg-[#0f1729]/40 ${wide ? "max-w-2xl" : "max-w-lg"}`}
    >
      {open ? (
        <div>
          <div className="flex items-center justify-between border-b border-line px-5 py-4">
            <h2 className="text-[16px] font-semibold">{title}</h2>
            <button onClick={onClose} className="rounded-md p-1 text-ink-3 hover:bg-bg hover:text-ink" aria-label="Close">
              <X className="h-4 w-4" />
            </button>
          </div>
          <div className="max-h-[70vh] overflow-y-auto px-5 py-5">{children}</div>
          {footer ? <div className="flex justify-end gap-2 border-t border-line px-5 py-3.5">{footer}</div> : null}
        </div>
      ) : null}
    </dialog>
  );
}
