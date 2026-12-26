import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { CheckCircle2, Inbox, Search, UserPlus } from "lucide-react";
import { useState, type FormEvent } from "react";
import { Link, useParams, useSearchParams } from "react-router-dom";
import { BandBadge, ClaimStatusBadge, DocumentLink, History, QualityBadge, ReadinessReportView } from "../../components/Domain";
import { Alert, Button, ButtonLink, Card, DefinitionList, EmptyState, ErrorAlert, Field, PageHeader, Spinner, Stat, Table, td } from "../../components/ui";
import { api } from "../../lib/api";
import { date, dateTime, inr, spaced } from "../../lib/format";
import type { ClaimStatus, OfficerClaim, QueueItem, ScoreBand } from "../../lib/types";

type Dash = { submitted: number; underReview: number; assignedToMe: number; decidedLast30Days: number; queueByBand: Record<string, number>; oldest: QueueItem[]; decisionsByDay: { day: string; approved: number; rejected: number }[] };

function QueueTable({ items, empty }: { items: QueueItem[]; empty?: string }) {
  if (items.length === 0) return <EmptyState icon={<Inbox className="h-5 w-5" />} title={empty ?? "The queue is empty"}>New submissions will appear here.</EmptyState>;
  return (
    <Table head={["Claim", "Customer / patient", "Diagnosis", "Submitted", "Score", "Bill", "Estimate", "Status", "Assigned"]} minWidth={1080}>
      {items.map((c) => (
        <tr key={c.id} className="hover:bg-[#f9fafb]">
          <td className={td}><Link to={`/officer/claims/${c.id}`} className="font-semibold text-brand hover:underline">{c.number}</Link><div className="text-[12px] text-ink-3">{spaced(c.type)}</div></td>
          <td className={td}>{c.customer}<div className="text-[12px] text-ink-3">{c.patient} ({c.relationship})</div></td>
          <td className={td}>{c.diagnosis}<div className="text-[12px] text-ink-3">{c.hospital}</div></td>
          <td className={`${td} whitespace-nowrap text-ink-2`}>{date(c.submittedOn)}</td>
          <td className={td}><BandBadge band={c.band} score={c.score} /></td>
          <td className={`${td} tabular`}>{inr(c.billTotal)}</td>
          <td className={`${td} tabular`}>{inr(c.estimatedPayable)}</td>
          <td className={td}><ClaimStatusBadge status={c.status} /></td>
          <td className={`${td} text-[13px] ${c.assignedToMe ? "font-semibold text-brand" : "text-ink-2"}`}>{c.assignedToMe ? "You" : c.assignedTo ?? "—"}</td>
        </tr>
      ))}
    </Table>
  );
}

export function OfficerDashboard() {
  const { data, error, isLoading } = useQuery({ queryKey: ["dashboard", "officer"], queryFn: () => api.get<Dash>("/dashboard/officer") });
  if (isLoading) return <Spinner />;
  if (!data) return <ErrorAlert error={error} />;
  const max = Math.max(1, ...data.decisionsByDay.map((d) => d.approved + d.rejected));
  return (
    <>
      <PageHeader title="Claims overview" subtitle="Your verification workload." actions={<ButtonLink to="/officer/queue">Open the queue</ButtonLink>} />
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <Stat label="Waiting for review" value={data.submitted} tone="info" />
        <Stat label="Under review" value={data.underReview} tone="violet" />
        <Stat label="Assigned to you" value={data.assignedToMe} />
        <Stat label="Decided in 30 days" value={data.decidedLast30Days} tone="ok" />
      </div>
      <div className="mt-5 grid gap-5 lg:grid-cols-[1.5fr_1fr]">
        <Card title="Decisions, last 30 days">
          <div className="flex h-40 items-end gap-1" role="img" aria-label="Approved and rejected decisions per day">
            {data.decisionsByDay.map((d) => (
              <div key={d.day} className="flex h-full flex-1 flex-col justify-end gap-px" title={`${date(d.day)}: ${d.approved} approved, ${d.rejected} rejected`}>
                <div className="rounded-t-sm bg-bad/80" style={{ height: `${(d.rejected / max) * 100}%` }} />
                <div className="rounded-t-sm bg-brand" style={{ height: `${(d.approved / max) * 100}%` }} />
              </div>
            ))}
          </div>
          <div className="mt-3 flex gap-4 text-[12px] text-ink-3">
            <span className="flex items-center gap-1.5"><span className="h-2.5 w-2.5 rounded-sm bg-brand" />Approved</span>
            <span className="flex items-center gap-1.5"><span className="h-2.5 w-2.5 rounded-sm bg-bad/80" />Rejected</span>
          </div>
        </Card>
        <Card title="Open queue by score band">
          <ul className="space-y-3">
            {(["High", "Medium", "Low"] as ScoreBand[]).map((b) => {
              const n = data.queueByBand[b] ?? 0;
              const total = Object.values(data.queueByBand).reduce((a, x) => a + x, 0) || 1;
              return (
                <li key={b}>
                  <div className="flex justify-between text-[14px]"><Link to={`/officer/queue?band=${b}`} className="font-medium hover:underline">{b}</Link><span className="tabular text-ink-2">{n}</span></div>
                  <div className="mt-1 h-2 overflow-hidden rounded-full bg-bg"><div className={`h-full rounded-full ${b === "High" ? "bg-ok" : b === "Medium" ? "bg-[#dc6803]" : "bg-bad"}`} style={{ width: `${(n / total) * 100}%` }} /></div>
                </li>
              );
            })}
          </ul>
        </Card>
      </div>
      <div className="mt-5"><Card title="Waiting longest" padded={false}><QueueTable items={data.oldest} empty="Nothing is waiting" /></Card></div>
    </>
  );
}

export function Queue() {
  const [params, setParams] = useSearchParams();
  const status = params.get("status") ?? "Open";
  const band = params.get("band") ?? "";
  const mine = params.get("mine") === "true";
  const [q, setQ] = useState(params.get("q") ?? "");
  const setParam = (k: string, v: string) => { const n = new URLSearchParams(params); if (v) n.set(k, v); else n.delete(k); setParams(n, { replace: true }); };
  const qs = new URLSearchParams({ status, ...(band ? { band } : {}), ...(mine ? { mine: "true" } : {}), ...(params.get("q") ? { q: params.get("q")! } : {}) });
  const { data, error, isLoading, isFetching } = useQuery({ queryKey: ["queue", qs.toString()], queryFn: () => api.get<QueueItem[]>(`/officer/queue?${qs}`), placeholderData: keepPreviousData });
  return (
    <>
      <PageHeader title="Claim queue" subtitle={data ? `${data.length} ${data.length === 1 ? "claim" : "claims"}${isFetching ? " · updating…" : ""}` : undefined} />
      <Card padded={false}>
        <div className="flex flex-wrap items-end gap-3 border-b border-line p-4">
          <div className="flex gap-1 rounded-lg bg-bg p-1" role="tablist" aria-label="Status">
            {[["Open", "Open"], ["Submitted", "New"], ["UnderReview", "Under review"], ["Decided", "Decided"]].map(([v, l]) => (
              <button key={v} role="tab" aria-selected={status === v} onClick={() => setParam("status", v === "Open" ? "" : v)} className={`rounded-md px-3 py-1.5 text-[13px] font-semibold ${status === v ? "bg-surface text-ink shadow-[var(--shadow-card)]" : "text-ink-2 hover:text-ink"}`}>{l}</button>
            ))}
          </div>
          <select className="input w-auto" value={band} onChange={(e) => setParam("band", e.target.value)} aria-label="Score band">
            <option value="">All score bands</option><option value="High">High</option><option value="Medium">Medium</option><option value="Low">Low</option><option value="NotEligible">Not eligible</option>
          </select>
          <label className="flex items-center gap-2 text-[14px] font-medium"><input type="checkbox" checked={mine} onChange={(e) => setParam("mine", e.target.checked ? "true" : "")} className="h-4 w-4 accent-brand" />Assigned to me</label>
          <form onSubmit={(e: FormEvent) => { e.preventDefault(); setParam("q", q.trim()); }} className="relative ml-auto">
            <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-ink-3" aria-hidden />
            <input className="input pl-9" placeholder="Claim number or name" value={q} onChange={(e) => setQ(e.target.value)} aria-label="Search claims" />
          </form>
        </div>
        {isLoading ? <Spinner /> : error ? <div className="p-4"><ErrorAlert error={error} /></div> : <QueueTable items={data ?? []} empty="No claims match these filters" />}
      </Card>
    </>
  );
}

export function Review() {
  const { id } = useParams();
  const qc = useQueryClient();
  const key = ["officer-claim", id];
  const { data, error, isLoading } = useQuery({ queryKey: key, queryFn: () => api.get<OfficerClaim>(`/officer/claims/${id}`) });
  const [decision, setDecision] = useState<ClaimStatus>("Approved");
  const [amount, setAmount] = useState<string | null>(null);
  const [remarks, setRemarks] = useState("");
  const done = (c: OfficerClaim) => { qc.setQueryData(key, c); qc.invalidateQueries({ queryKey: ["queue"] }); qc.invalidateQueries({ queryKey: ["dashboard"] }); };
  const assign = useMutation({ mutationFn: () => api.send<OfficerClaim>("POST", `/officer/claims/${id}/assign`), onSuccess: done });
  const decide = useMutation({
    mutationFn: () => api.send<OfficerClaim>("POST", `/officer/claims/${id}/decision`, { decision, approvedAmount: decision === "Rejected" ? null : Number(amount ?? data!.suggestedAmount), remarks }),
    onSuccess: done,
  });
  if (isLoading) return <Spinner />;
  if (!data) return <ErrorAlert error={error} />;
  const s = data.summary;
  return (
    <>
      <PageHeader
        back={{ to: "/officer/queue", label: "Claim queue" }}
        title={<span className="flex flex-wrap items-center gap-3">{s.number} <ClaimStatusBadge status={s.status} /></span>}
        subtitle={`${s.customer} · ${s.patient} (${s.relationship}) · submitted ${dateTime(s.submittedOn)}`}
        actions={data.canDecide && !s.assignedToMe ? <Button variant="secondary" icon={<UserPlus className="h-4 w-4" />} loading={assign.isPending} onClick={() => assign.mutate()}>Assign to me</Button> : null}
      />
      <div className="grid gap-5 xl:grid-cols-[1fr_360px]">
        <div className="min-w-0"><ReadinessReportView report={data.report} pdfPath={`/officer/claims/${id}/report.pdf`} /></div>
        <aside className="space-y-5 xl:sticky xl:top-8 xl:self-start">
          <Card title="Decision">
            {data.canDecide ? (
              <form onSubmit={(e: FormEvent) => { e.preventDefault(); decide.mutate(); }} className="space-y-4">
                <div className="grid gap-2" role="radiogroup" aria-label="Decision">
                  {([["Approved", "Approve"], ["PartiallyApproved", "Partially approve"], ["Rejected", "Reject"]] as [ClaimStatus, string][]).map(([v, l]) => (
                    <label key={v} className={`flex cursor-pointer items-center gap-3 rounded-lg border px-3 py-2.5 text-[14px] font-medium ${decision === v ? (v === "Rejected" ? "border-bad bg-bad-soft/50" : "border-brand bg-brand-soft/50") : "border-line"}`}>
                      <input type="radio" name="decision" checked={decision === v} onChange={() => setDecision(v)} className="accent-brand" />{l}
                    </label>
                  ))}
                </div>
                {decision !== "Rejected" ? (
                  <Field label="Approved amount (₹)" hint={`Estimate ${inr(s.estimatedPayable)} · cover left ${inr(data.remainingSumInsured)}`}>
                    <input className="input tabular" type="number" min={1} step="0.01" value={amount ?? String(data.suggestedAmount)} onChange={(e) => setAmount(e.target.value)} required />
                  </Field>
                ) : null}
                <Field label="Remarks" hint="Shared with the customer. At least 5 characters.">
                  <textarea className="input min-h-[90px]" value={remarks} onChange={(e) => setRemarks(e.target.value)} required minLength={5} maxLength={500} />
                </Field>
                <ErrorAlert error={decide.error} />
                <Button type="submit" className="w-full" variant={decision === "Rejected" ? "danger" : "primary"} loading={decide.isPending} icon={<CheckCircle2 className="h-4 w-4" />}>Record decision</Button>
              </form>
            ) : (
              <Alert tone={s.status === "Rejected" ? "bad" : "ok"} title={claimDecided(s.status, data.report.approvedAmount)}>{data.history[data.history.length - 1]?.remarks}</Alert>
            )}
          </Card>
          <Card title="Customer">
            <DefinitionList cols={1} items={[["Name", s.customer], ["Email", data.customerEmail], ["Phone", data.customerPhone ?? "—"], ["City", data.customerCity ?? "—"], ["Assigned to", s.assignedToMe ? "You" : s.assignedTo ?? "Nobody yet"]]} />
          </Card>
          <Card title="Documents (secure viewer)">
            {data.documents.length === 0 ? <p className="text-[14px] text-ink-3">No documents uploaded.</p> : (
              <ul className="space-y-3">{data.documents.map((d) => <li key={d.id} className="text-[13px]"><div className="mb-1 font-medium">{d.documentType}</div><div className="flex flex-wrap items-center gap-2"><DocumentLink doc={d} /><QualityBadge quality={d.quality} remarks={d.remarks} /></div></li>)}</ul>
            )}
          </Card>
          <Card title="Timeline"><History items={data.history} /></Card>
        </aside>
      </div>
    </>
  );
}

const claimDecided = (s: ClaimStatus, amount: number | null) => (s === "Rejected" ? "Rejected" : `${s === "PartiallyApproved" ? "Partially approved" : "Approved"}: ${inr(amount)}`);
