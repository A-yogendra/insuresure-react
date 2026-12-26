import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useDeferredValue, useState } from "react";
import { useNavigate, useParams } from "react-router-dom";
import { MembersEditor } from "../../components/MembersEditor";
import { Button, Card, DefinitionList, ErrorAlert, PageHeader, Spinner } from "../../components/ui";
import { api } from "../../lib/api";
import { useAuth } from "../../lib/auth";
import { inr, lakh } from "../../lib/format";
import type { MemberInput, PlanDetails, PolicyListItem, Quote } from "../../lib/types";
import { QuoteErrors } from "./Policies";

export default function Buy() {
  const { planId } = useParams();
  const { user } = useAuth();
  const nav = useNavigate();
  const qc = useQueryClient();
  const plan = useQuery({ queryKey: ["plan", planId], queryFn: () => api.get<PlanDetails>(`/plans/${planId}`) });
  const [sumInsured, setSumInsured] = useState<number | null>(null);
  const [members, setMembers] = useState<MemberInput[]>([{ fullName: user?.name ?? "", dateOfBirth: "", gender: "Female", relationship: "Self", diseaseIds: [] }]);

  const p = plan.data?.plan;
  const si = sumInsured ?? p?.sumInsuredOptions[Math.min(1, (p?.sumInsuredOptions.length ?? 1) - 1)] ?? 0;
  const isComplete = (list: MemberInput[]) => list.length > 0 && list.every((m) => m.fullName.trim().length >= 2 && m.dateOfBirth);
  const complete = isComplete(members);
  // The quote follows a deferred copy of the form; gate it on that same copy so a half-typed member is never sent.
  const request = useDeferredValue({ planId: Number(planId), sumInsured: si, members });

  const quote = useQuery({
    queryKey: ["quote", request],
    queryFn: () => api.send<Quote>("POST", "/policies/quote", request),
    enabled: Boolean(p) && isComplete(request.members),
    placeholderData: keepPreviousData,
  });

  const buy = useMutation({
    mutationFn: () => api.send<PolicyListItem>("POST", "/policies", { planId: Number(planId), sumInsured: si, members }),
    onSuccess: (pol) => { qc.invalidateQueries({ queryKey: ["policies"] }); nav(`/app/policies/${pol.id}/pay`); },
  });

  if (plan.isLoading) return <Spinner />;
  if (!p) return <ErrorAlert error={plan.error} />;

  return (
    <>
      <PageHeader back={{ to: `/plans/${p.id}`, label: p.name }} title={`Buy ${p.name}`} subtitle={p.type === "Floater" ? "One sum insured shared by the whole family." : "Individual cover for one person."} />
      <div className="grid gap-5 lg:grid-cols-[1fr_360px]">
        <div className="space-y-5">
          <Card title="1. Choose your cover">
            <div className="flex flex-wrap gap-2" role="radiogroup" aria-label="Sum insured">
              {p.sumInsuredOptions.map((v) => (
                <button key={v} type="button" role="radio" aria-checked={v === si} onClick={() => setSumInsured(v)}
                  className={`rounded-lg border px-4 py-2.5 text-[14px] font-semibold transition-colors ${v === si ? "border-brand bg-brand-soft text-brand" : "border-line-2 hover:border-ink-3"}`}>
                  {lakh(v)}
                </button>
              ))}
            </div>
          </Card>
          <Card title="2. Who is covered">
            <MembersEditor members={members} onChange={setMembers} />
            {p.type === "Individual" && members.length > 1 ? <p className="mt-3 text-[13px] text-warn">An individual plan covers one person. Remove the extra members or choose a floater plan.</p> : null}
          </Card>
        </div>

        <div className="lg:sticky lg:top-8 lg:self-start">
          <Card title="Your quote">
            {!complete ? (
              <p className="text-[14px] text-ink-3">Fill in every member's name and date of birth to see the premium.</p>
            ) : quote.isLoading ? <Spinner label="Calculating…" /> : quote.data && !quote.data.isValid ? (
              <QuoteErrors errors={quote.data.errors} />
            ) : quote.data ? (
              <>
                <div className="text-[34px] font-bold tracking-[-0.03em] tabular">{inr(quote.data.annualPremium)}<span className="text-[14px] font-normal text-ink-3"> / year</span></div>
                <div className="mt-4">
                  <DefinitionList cols={1} items={[
                    ["Base rate", `${inr(quote.data.baseRate)} (eldest member, age ${quote.data.ratedAge})`],
                    ["Family", `${quote.data.adultCount} ${quote.data.adultCount === 1 ? "adult" : "adults"}, ${quote.data.childCount} ${quote.data.childCount === 1 ? "child" : "children"}`],
                    ["Family loading", `× ${quote.data.loadFactor.toFixed(2)}`],
                    ["Sum insured", inr(si)],
                  ]} />
                </div>
              </>
            ) : <ErrorAlert error={quote.error} />}
            <ErrorAlert error={buy.error} />
            <Button className="mt-5 w-full" disabled={!quote.data?.isValid || quote.isFetching} loading={buy.isPending} onClick={() => buy.mutate()}>Continue to payment</Button>
            <p className="mt-3 text-[12px] text-ink-3">The policy starts on the day you pay. Payment is simulated.</p>
          </Card>
        </div>
      </div>
    </>
  );
}
