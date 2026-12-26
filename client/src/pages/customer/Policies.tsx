import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { CreditCard, RefreshCw, Shield } from "lucide-react";
import { useState } from "react";
import { Link, useNavigate, useParams } from "react-router-dom";
import { ClaimStatusBadge, PolicyStatusBadge } from "../../components/Domain";
import { MembersEditor } from "../../components/MembersEditor";
import { Alert, Button, ButtonLink, Card, DefinitionList, EmptyState, ErrorAlert, PageHeader, Spinner, Stat, Table, td } from "../../components/ui";
import { api } from "../../lib/api";
import { date, dateTime, inr, spaced } from "../../lib/format";
import type { MemberInput, PaymentMode, PolicyDetails, PolicyListItem, RenewalPreview } from "../../lib/types";

export function QuoteErrors({ errors }: { errors: string[] }) {
  return (
    <Alert tone="bad" title="This combination can't be quoted">
      <ul className="list-disc pl-4">{errors.map((e) => <li key={e}>{e}</li>)}</ul>
    </Alert>
  );
}

export function PolicyList() {
  const { data, error, isLoading } = useQuery({ queryKey: ["policies"], queryFn: () => api.get<PolicyListItem[]>("/policies") });
  return (
    <>
      <PageHeader title="My policies" subtitle="Every policy year, including renewals." actions={<ButtonLink to="/plans">Buy a policy</ButtonLink>} />
      {isLoading ? <Spinner /> : <ErrorAlert error={error} />}
      {data ? (
        <Card padded={false}>
          {data.length === 0 ? (
            <EmptyState icon={<Shield className="h-5 w-5" />} title="No policies yet" action={<ButtonLink to="/plans" size="sm">Compare plans</ButtonLink>}>Choose a plan and cover your family in a few minutes.</EmptyState>
          ) : (
            <Table head={["Policy", "Plan", "Period", "Cover remaining", "Premium", "Status", ""]} minWidth={860}>
              {data.map((p) => (
                <tr key={p.id} className="hover:bg-[#f9fafb]">
                  <td className={td}><Link to={`/app/policies/${p.id}`} className="font-semibold text-brand hover:underline">{p.number}</Link><div className="text-[12px] text-ink-3">{p.memberCount} {p.memberCount === 1 ? "member" : "members"}</div></td>
                  <td className={td}>{p.planName}<div className="text-[12px] text-ink-3">{p.planType}</div></td>
                  <td className={`${td} whitespace-nowrap text-ink-2`}>{date(p.startDate)} – {date(p.endDate)}</td>
                  <td className={`${td} tabular`}>{inr(p.remainingSumInsured)} <span className="text-ink-3">/ {inr(p.sumInsured)}</span></td>
                  <td className={`${td} tabular`}>{inr(p.premium)}</td>
                  <td className={td}><PolicyStatusBadge status={p.status} /></td>
                  <td className={`${td} text-right`}>
                    {p.awaitingPayment ? <ButtonLink to={`/app/policies/${p.id}/pay`} size="sm">Pay</ButtonLink> : p.canRenew ? <ButtonLink to={`/app/policies/${p.id}/renew`} size="sm" variant="secondary">Renew</ButtonLink> : null}
                  </td>
                </tr>
              ))}
            </Table>
          )}
        </Card>
      ) : null}
    </>
  );
}

export function PolicyDetailsPage() {
  const { id } = useParams();
  const { data, error, isLoading } = useQuery({ queryKey: ["policy", id], queryFn: () => api.get<PolicyDetails>(`/policies/${id}`) });
  if (isLoading) return <Spinner />;
  if (!data) return <ErrorAlert error={error} />;
  const s = data.summary;
  return (
    <>
      <PageHeader
        back={{ to: "/app/policies", label: "My policies" }}
        title={<span className="flex flex-wrap items-center gap-3">{s.number} <PolicyStatusBadge status={s.status} /></span>}
        subtitle={`${s.planName} · ${date(s.startDate)} to ${date(s.endDate)}`}
        actions={<>
          {s.awaitingPayment ? <ButtonLink to={`/app/policies/${s.id}/pay`} icon={<CreditCard className="h-4 w-4" />}>Pay {inr(s.premium)}</ButtonLink> : null}
          {s.canRenew ? <ButtonLink to={`/app/policies/${s.id}/renew`} variant="secondary" icon={<RefreshCw className="h-4 w-4" />}>Renew</ButtonLink> : null}
          {s.status === "Active" ? <ButtonLink to="/app/claims/new">Raise a claim</ButtonLink> : null}
        </>}
      />
      {data.renewalId ? <div className="mb-5"><Alert tone="info">This policy has been renewed. <Link className="font-semibold underline" to={`/app/policies/${data.renewalId}`}>View the renewal</Link>.</Alert></div> : null}
      <div className="grid gap-4 sm:grid-cols-3">
        <Stat label="Sum insured" value={inr(s.sumInsured)} />
        <Stat label="Remaining this year" value={inr(s.remainingSumInsured)} tone="ok" />
        <Stat label="Claims approved" value={inr(data.approvedTotal)} />
      </div>
      <div className="mt-5 grid gap-5 lg:grid-cols-[1.4fr_1fr]">
        <div className="space-y-5">
          <Card title="Insured members" padded={false}>
            <Table head={["Name", "Relationship", "Age", "Joined", "Declared conditions"]} minWidth={620}>
              {data.members.map((m) => (
                <tr key={m.id}>
                  <td className={`${td} font-medium`}>{m.fullName}</td>
                  <td className={td}>{m.relationship}</td>
                  <td className={`${td} tabular`}>{m.age}</td>
                  <td className={`${td} text-ink-2`}>{date(m.joinedDate)}</td>
                  <td className={`${td} text-[13px] text-ink-2`}>{m.conditions.length ? m.conditions.map((c) => c.disease).join(", ") : "None"}</td>
                </tr>
              ))}
            </Table>
          </Card>
          <Card title="Claims on this policy year" padded={false}>
            {data.claims.length === 0 ? <p className="px-5 py-6 text-[14px] text-ink-3">No claims yet.</p> : (
              <Table head={["Claim", "Patient", "Claimed", "Approved", "Status"]} minWidth={560}>
                {data.claims.map((c) => (
                  <tr key={c.id}>
                    <td className={td}><Link to={`/app/claims/${c.id}`} className="font-semibold text-brand hover:underline">{c.number}</Link></td>
                    <td className={td}>{c.member}</td>
                    <td className={`${td} tabular`}>{inr(c.claimed)}</td>
                    <td className={`${td} tabular`}>{inr(c.approved)}</td>
                    <td className={td}><ClaimStatusBadge status={c.status} /></td>
                  </tr>
                ))}
              </Table>
            )}
          </Card>
        </div>
        <div className="space-y-5">
          <Card title="Plan terms">
            <DefinitionList cols={1} items={[
              ["Room rent cap", `${data.plan.roomRentPercent}% of sum insured per day`],
              ["Co-pay", `${data.plan.coPayPercent}%`],
              ["Deductible", inr(data.plan.deductible)],
              ["Pre-existing waiting", `${data.plan.pedWaitingMonths} months from ${date(data.firstInceptionDate)}`],
            ]} />
          </Card>
          <Card title="Payments">
            {data.payments.length === 0 ? <p className="text-[14px] text-ink-3">No payments yet.</p> : (
              <ul className="space-y-3">
                {data.payments.map((p, i) => (
                  <li key={i} className="flex items-center justify-between gap-3 text-[14px]">
                    <div><div className="font-medium">{inr(p.amount)} · {spaced(p.mode)}</div><div className="text-[12px] text-ink-3">{dateTime(p.paidOn)} · {p.transactionRef}</div></div>
                    <span className="text-[12px] font-semibold text-ok">{p.status}</span>
                  </li>
                ))}
              </ul>
            )}
          </Card>
          {data.previousYears.length ? (
            <Card title="Previous policy years">
              <ul className="space-y-2 text-[14px]">
                {data.previousYears.map((p) => (
                  <li key={p.id} className="flex justify-between gap-3"><Link to={`/app/policies/${p.id}`} className="font-medium text-brand hover:underline">{p.number}</Link><span className="text-ink-3">{date(p.startDate)} – {date(p.endDate)}</span></li>
                ))}
              </ul>
            </Card>
          ) : null}
        </div>
      </div>
    </>
  );
}

export function PayPolicy() {
  const { id } = useParams();
  const nav = useNavigate();
  const qc = useQueryClient();
  const [mode, setMode] = useState<PaymentMode>("UPI");
  const { data, error, isLoading } = useQuery({ queryKey: ["policy", id], queryFn: () => api.get<PolicyDetails>(`/policies/${id}`) });
  const pay = useMutation({
    mutationFn: () => api.send<PolicyListItem>("POST", `/policies/${id}/pay`, { mode }),
    onSuccess: () => { qc.invalidateQueries(); nav(`/app/policies/${id}`); },
  });
  if (isLoading) return <Spinner />;
  if (!data) return <ErrorAlert error={error} />;
  const s = data.summary;
  return (
    <>
      <PageHeader back={{ to: `/app/policies/${id}`, label: s.number }} title="Pay your premium" subtitle="This is a simulated payment: no money moves." />
      <div className="grid gap-5 lg:grid-cols-[1fr_380px]">
        <Card title="Payment method">
          {!s.awaitingPayment ? <Alert tone="info">This policy is not waiting for payment.</Alert> : (
            <div className="space-y-3" role="radiogroup" aria-label="Payment method">
              {(["UPI", "Card", "NetBanking"] as PaymentMode[]).map((m) => (
                <label key={m} className={`flex cursor-pointer items-center gap-3 rounded-lg border p-4 ${mode === m ? "border-brand bg-brand-soft/50" : "border-line"}`}>
                  <input type="radio" name="mode" checked={mode === m} onChange={() => setMode(m)} className="accent-brand" />
                  <span className="font-medium">{m === "NetBanking" ? "Net banking" : m === "Card" ? "Debit or credit card" : "UPI"}</span>
                </label>
              ))}
              <ErrorAlert error={pay.error} />
              <Button className="mt-2 w-full" loading={pay.isPending} onClick={() => pay.mutate()} icon={<CreditCard className="h-4 w-4" />}>Pay {inr(s.premium)}</Button>
            </div>
          )}
        </Card>
        <Card title="Summary">
          <DefinitionList cols={1} items={[["Plan", s.planName], ["Policy", s.number], ["Sum insured", inr(s.sumInsured)], ["Members", String(s.memberCount)], ["Annual premium", inr(s.premium)]]} />
        </Card>
      </div>
    </>
  );
}

export function RenewPolicy() {
  const { id } = useParams();
  const nav = useNavigate();
  const qc = useQueryClient();
  const [added, setAdded] = useState<MemberInput[]>([]);
  const valid = added.every((m) => m.fullName.trim() && m.dateOfBirth);
  const preview = useQuery({
    queryKey: ["renewal", id, valid ? added : "invalid"],
    queryFn: () => api.send<RenewalPreview>("POST", `/policies/${id}/renewal/preview`, { addedMembers: valid ? added : [] }),
  });
  const renew = useMutation({
    mutationFn: () => api.send<PolicyListItem>("POST", `/policies/${id}/renewal`, { addedMembers: added }),
    onSuccess: (p) => { qc.invalidateQueries(); nav(`/app/policies/${p.id}/pay`); },
  });
  const p = preview.data;
  return (
    <>
      <PageHeader back={{ to: `/app/policies/${id}`, label: "Policy" }} title="Renew your policy" subtitle="Members and declared conditions carry over. You can add new members." />
      <ErrorAlert error={preview.error} />
      {p ? (
        <div className="grid gap-5 lg:grid-cols-[1fr_360px]">
          <div className="space-y-5">
            <Card title="Carried-over members" padded={false}>
              <Table head={["Name", "Relationship", "Age", "Conditions"]} minWidth={480}>
                {p.carriedMembers.map((m) => <tr key={m.id}><td className={`${td} font-medium`}>{m.fullName}</td><td className={td}>{m.relationship}</td><td className={`${td} tabular`}>{m.age}</td><td className={`${td} text-ink-2`}>{m.conditions.map((c) => c.disease).join(", ") || "None"}</td></tr>)}
              </Table>
            </Card>
            <Card title="Add members (optional)">
              {added.length ? <MembersEditor members={added} onChange={setAdded} allowRemoveFirst /> : (
                <Button variant="secondary" size="sm" onClick={() => setAdded([{ fullName: "", dateOfBirth: "", gender: "Female", relationship: "Son", diseaseIds: [] }])}>Add a member</Button>
              )}
            </Card>
          </div>
          <Card title="Renewal quote">
            <DefinitionList cols={1} items={[
              ["New period", `${date(p.newStartDate)} – ${date(p.newEndDate)}`],
              ["Continuity", p.isContinuous ? "Continuous: waiting periods keep counting" : "Gap after grace period: waiting periods restart"],
              ["Sum insured", inr(p.sumInsured)],
            ]} />
            <div className="my-4 border-t border-line" />
            {p.quote.isValid ? <div className="text-[28px] font-bold tabular">{inr(p.quote.annualPremium)}<span className="text-[14px] font-normal text-ink-3"> / year</span></div> : <QuoteErrors errors={p.quote.errors} />}
            <ErrorAlert error={renew.error} />
            <Button className="mt-4 w-full" disabled={!p.quote.isValid || !valid} loading={renew.isPending} onClick={() => renew.mutate()}>Confirm and pay</Button>
          </Card>
        </div>
      ) : <Spinner />}
    </>
  );
}
