import { useQuery } from "@tanstack/react-query";
import { useMemo, useState } from "react";
import { useParams } from "react-router-dom";
import { PublicHeader } from "../../components/Shell";
import { Badge, ButtonLink, Card, DefinitionList, ErrorAlert, PageHeader, Spinner, Table, td } from "../../components/ui";
import { api } from "../../lib/api";
import { useAuth } from "../../lib/auth";
import { inr, lakh } from "../../lib/format";
import type { PlanDetails as PlanDetailsT } from "../../lib/types";
import { PlanFacts } from "./Plans";

export default function PlanDetails() {
  const { id } = useParams();
  const { user } = useAuth();
  const { data, error, isLoading } = useQuery({ queryKey: ["plan", id], queryFn: () => api.get<PlanDetailsT>(`/plans/${id}`) });
  const [si, setSi] = useState<number | null>(null);
  const sums = useMemo(() => [...new Set(data?.rates.map((r) => r.sumInsured))].sort((a, b) => a - b), [data]);
  const selected = si ?? sums[0];

  return (
    <div className="min-h-svh">
      <PublicHeader right={<ButtonLink to="/plans" variant="ghost" size="sm">All plans</ButtonLink>} />
      <main className="mx-auto max-w-6xl px-4 py-10 sm:px-6">
        {isLoading ? <Spinner /> : <ErrorAlert error={error} />}
        {data ? (
          <>
            <PageHeader
              back={{ to: "/plans", label: "All plans" }}
              title={<span className="flex items-center gap-3">{data.plan.name} <Badge tone="brand">{data.plan.type}</Badge></span>}
              subtitle={`From ${inr(data.plan.fromPremium)} a year`}
              actions={<ButtonLink to={user?.role === "Customer" ? `/app/buy/${data.plan.id}` : `/register?plan=${data.plan.id}`}>Buy this plan</ButtonLink>}
            />
            <div className="grid gap-5 lg:grid-cols-[1fr_1.4fr]">
              <div className="space-y-5">
                <Card title="What's covered"><PlanFacts p={data.plan} /></Card>
                <Card title="Waiting periods">
                  <DefinitionList cols={1} items={[
                    ["Initial waiting", `${data.plan.initialWaitingDays} days (accidents covered from day one)`],
                    ["Pre-existing conditions", `${data.plan.pedWaitingMonths} months`],
                    ["Specific diseases (default)", `${data.plan.defaultSpecificWaitingMonths} months`],
                    ...(data.plan.type === "Floater" ? [["Family loading", `+${data.plan.floaterAdultLoadPercent}% per extra adult, +${data.plan.floaterChildLoadPercent}% per child`] as [string, string]] : []),
                  ]} />
                </Card>
              </div>
              <div className="space-y-5">
                <Card title="Annual premium" actions={
                  <div className="flex flex-wrap gap-1" role="group" aria-label="Sum insured">
                    {sums.map((s) => (
                      <button key={s} onClick={() => setSi(s)} aria-pressed={s === selected} className={`rounded-md px-2.5 py-1 text-[13px] font-semibold ${s === selected ? "bg-brand text-white" : "bg-bg text-ink-2 hover:text-ink"}`}>{lakh(s)}</button>
                    ))}
                  </div>
                } padded={false}>
                  <Table head={["Age of eldest member", "Annual premium"]} minWidth={320}>
                    {data.rates.filter((r) => r.sumInsured === selected).map((r) => (
                      <tr key={`${r.ageFrom}-${r.ageTo}`}><td className={td}>{r.ageFrom}–{r.ageTo} years</td><td className={`${td} font-semibold tabular`}>{inr(r.annualPremium)}</td></tr>
                    ))}
                  </Table>
                </Card>
                {data.diseaseRules.length ? (
                  <Card title="Disease-specific rules" padded={false}>
                    <Table head={["Disease", "Waiting period", "Sub-limit"]} minWidth={420}>
                      {data.diseaseRules.map((r) => (
                        <tr key={r.icd10Code}><td className={td}>{r.disease} <span className="text-ink-3">({r.icd10Code})</span></td><td className={td}>{r.waitingMonths != null ? `${r.waitingMonths} months` : "Plan default"}</td><td className={`${td} tabular`}>{r.subLimitAmount != null ? inr(r.subLimitAmount) : "—"}</td></tr>
                      ))}
                    </Table>
                  </Card>
                ) : null}
              </div>
            </div>
          </>
        ) : null}
      </main>
    </div>
  );
}
