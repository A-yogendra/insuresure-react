import { useQuery } from "@tanstack/react-query";
import { Check } from "lucide-react";
import { Link } from "react-router-dom";
import { PublicHeader } from "../../components/Shell";
import { Badge, ButtonLink, ErrorAlert, Spinner } from "../../components/ui";
import { api } from "../../lib/api";
import { homeFor, useAuth } from "../../lib/auth";
import { inr, lakh } from "../../lib/format";
import type { PlanSummary } from "../../lib/types";

export function PlanFacts({ p }: { p: PlanSummary }) {
  return (
    <ul className="space-y-2 text-[14px] text-ink-2">
      {[
        `Room rent up to ${p.roomRentPercent}% of sum insured per day`,
        `ICU up to ${p.icuRentPercent}% of sum insured per day`,
        p.coPayPercent ? `${p.coPayPercent}% co-pay on every claim` : "No co-pay",
        p.deductible ? `${inr(p.deductible)} deductible per claim` : "No deductible",
        `Pre-existing conditions covered after ${p.pedWaitingMonths} months`,
        `Entry age ${p.minEntryAge}–${p.maxEntryAge}`,
      ].map((t) => (
        <li key={t} className="flex gap-2"><Check className="mt-0.5 h-4 w-4 shrink-0 text-brand" aria-hidden />{t}</li>
      ))}
    </ul>
  );
}

export default function Plans() {
  const { user } = useAuth();
  const { data, error, isLoading } = useQuery({ queryKey: ["plans"], queryFn: () => api.get<PlanSummary[]>("/plans") });
  return (
    <div className="min-h-svh">
      <PublicHeader right={user ? <ButtonLink to={homeFor(user.role)} size="sm">Dashboard</ButtonLink> : <><Link to="/login" className="rounded-lg px-3 py-2 text-ink-2 hover:text-ink">Sign in</Link><ButtonLink to="/register" size="sm">Get covered</ButtonLink></>} />
      <main className="mx-auto max-w-6xl px-4 py-10 sm:px-6">
        <h1 className="text-[28px] font-bold tracking-[-0.02em]">Health insurance plans</h1>
        <p className="mt-1 text-[15px] text-ink-2">Premiums depend on the age of the eldest member and the sum insured you choose.</p>
        <div className="mt-8">
          {isLoading ? <Spinner /> : <ErrorAlert error={error} />}
          <div className="grid gap-5 md:grid-cols-2 xl:grid-cols-4">
            {data?.map((p) => (
              <article key={p.id} className="flex flex-col rounded-xl border border-line bg-surface p-5 shadow-[var(--shadow-card)]">
                <div className="flex items-start justify-between gap-2">
                  <h2 className="text-[18px] font-bold">{p.name}</h2>
                  <Badge tone={p.type === "Floater" ? "brand" : "neutral"}>{p.type}</Badge>
                </div>
                <div className="mt-3">
                  <span className="text-[13px] text-ink-3">From </span>
                  <span className="text-[26px] font-bold tracking-[-0.02em] tabular">{inr(p.fromPremium)}</span>
                  <span className="text-[13px] text-ink-3"> / year</span>
                </div>
                <div className="mt-1 text-[13px] text-ink-3">Cover {lakh(p.sumInsuredOptions[0])} to {lakh(p.sumInsuredOptions[p.sumInsuredOptions.length - 1])}</div>
                <div className="my-5 border-t border-line" />
                <div className="flex-1"><PlanFacts p={p} /></div>
                <div className="mt-6 flex gap-2">
                  <ButtonLink to={`/plans/${p.id}`} variant="secondary" size="sm" className="flex-1">Details</ButtonLink>
                  <ButtonLink to={user?.role === "Customer" ? `/app/buy/${p.id}` : `/register?plan=${p.id}`} size="sm" className="flex-1">Buy</ButtonLink>
                </div>
              </article>
            ))}
          </div>
        </div>
      </main>
    </div>
  );
}
