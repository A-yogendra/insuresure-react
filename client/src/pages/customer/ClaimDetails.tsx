import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { AlertTriangle, CheckCircle2, FileText, Info, Pencil, Send, ShieldCheck, Trash2, Upload, XCircle } from "lucide-react";
import { useRef, useState, type FormEvent } from "react";
import { Link, useParams } from "react-router-dom";
import { ClaimStatusBadge, DocumentLink, History, QualityBadge, ScoreRing } from "../../components/Domain";
import { Alert, Button, ButtonLink, Card, DefinitionList, ErrorAlert, Field, PageHeader, Spinner, Table, td } from "../../components/ui";
import { api } from "../../lib/api";
import { date, dateTime, inr, spaced } from "../../lib/format";
import type { BillCategory, CheckResult, ClaimDetails as ClaimDetailsT, DocumentInfo, Option, RuleResult } from "../../lib/types";

function RuleRow({ r }: { r: RuleResult }) {
  const icon = r.severity === "Info" ? <Info className="h-4 w-4 text-info" aria-label="Information" />
    : r.passed ? <CheckCircle2 className="h-4 w-4 text-ok" aria-label="Passed" />
    : r.severity === "Block" ? <XCircle className="h-4 w-4 text-bad" aria-label="Blocking" />
    : <AlertTriangle className="h-4 w-4 text-warn" aria-label="Warning" />;
  return (
    <li className="flex gap-3 px-5 py-3 text-[14px]">
      <span className="mt-0.5">{icon}</span>
      <span className="flex-1">{r.message}</span>
      {r.scoreImpact ? <span className="text-[13px] font-semibold text-bad tabular">{r.scoreImpact}</span> : null}
    </li>
  );
}

function AddBillLine({ claim, onSaved }: { claim: ClaimDetailsT; onSaved: (c: ClaimDetailsT) => void }) {
  const cats = useQuery({ queryKey: ["bill-categories"], queryFn: () => api.get<BillCategory[]>("/lookups/bill-categories"), staleTime: Infinity });
  const nonPayable = useQuery({ queryKey: ["non-payable"], queryFn: () => api.get<Option[]>("/lookups/non-payable-items"), staleTime: Infinity });
  const blank = { categoryId: "", nonPayableItemId: "", description: "", billDate: claim.input.admissionDate.slice(0, 10), days: "", ratePerDay: "", billedAmount: "" };
  const [f, setF] = useState(blank);
  const set = (k: keyof typeof blank) => (e: { target: { value: string } }) => setF((x) => ({ ...x, [k]: e.target.value }));
  const cat = cats.data?.find((c) => String(c.id) === f.categoryId);
  const m = useMutation({
    mutationFn: () => api.send<ClaimDetailsT>("POST", `/claims/${claim.summary.id}/bill-items`, {
      categoryId: Number(f.categoryId), nonPayableItemId: f.nonPayableItemId ? Number(f.nonPayableItemId) : null, description: f.description,
      billDate: f.billDate, days: cat?.isRoomOrIcu ? Number(f.days) : null, ratePerDay: cat?.isRoomOrIcu ? Number(f.ratePerDay) : null,
      billedAmount: Number(cat?.isRoomOrIcu && f.days && f.ratePerDay ? Number(f.days) * Number(f.ratePerDay) : f.billedAmount),
    }),
    onSuccess: (c) => { onSaved(c); setF(blank); },
  });
  return (
    <form onSubmit={(e: FormEvent) => { e.preventDefault(); m.mutate(); }} className="space-y-3 border-t border-line bg-[#f9fafb] px-5 py-4">
      <div className="text-[13px] font-semibold">Add a bill line</div>
      <ErrorAlert error={m.error} />
      <div className="grid gap-3 sm:grid-cols-[1fr_1.6fr_150px]">
        <Field label="Category">
          <select className="input" value={f.categoryId} onChange={set("categoryId")} required>
            <option value="">Choose…</option>
            {cats.data?.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
          </select>
        </Field>
        <Field label="Description"><input className="input" value={f.description} onChange={set("description")} placeholder="e.g. Single private room" required minLength={2} /></Field>
        <Field label="Bill date"><input className="input" type="date" value={f.billDate} onChange={set("billDate")} required /></Field>
      </div>
      <div className="grid gap-3 sm:grid-cols-[1fr_1fr_1fr_1.6fr]">
        {cat?.isRoomOrIcu ? (
          <>
            <Field label="Days"><input className="input" type="number" min={1} value={f.days} onChange={set("days")} required /></Field>
            <Field label="Rate per day (₹)"><input className="input" type="number" min={1} step="0.01" value={f.ratePerDay} onChange={set("ratePerDay")} required /></Field>
            <Field label="Billed (₹)"><input className="input" disabled value={f.days && f.ratePerDay ? (Number(f.days) * Number(f.ratePerDay)).toFixed(2) : ""} /></Field>
          </>
        ) : (
          <div className="sm:col-span-3">
            <Field label="Billed amount (₹)"><input className="input" type="number" min={0.01} step="0.01" value={f.billedAmount} onChange={set("billedAmount")} required /></Field>
          </div>
        )}
        <Field label="Non-payable item (optional)" hint="Pick one if this line is a consumable the policy never pays for.">
          <select className="input" value={f.nonPayableItemId} onChange={set("nonPayableItemId")}>
            <option value="">None</option>
            {nonPayable.data?.map((n) => <option key={n.id} value={n.id}>{n.label}</option>)}
          </select>
        </Field>
      </div>
      <div className="flex justify-end"><Button type="submit" size="sm" loading={m.isPending}>Add line</Button></div>
    </form>
  );
}

function UploadButton({ claimId, docTypeId, onSaved, label = "Upload" }: { claimId: number; docTypeId: number; onSaved: (c: ClaimDetailsT) => void; label?: string }) {
  const ref = useRef<HTMLInputElement>(null);
  const m = useMutation({
    mutationFn: (file: File) => {
      const fd = new FormData();
      fd.append("docTypeId", String(docTypeId));
      fd.append("file", file);
      return api.send<ClaimDetailsT>("POST", `/claims/${claimId}/documents`, fd);
    },
    onSuccess: onSaved,
  });
  return (
    <div>
      <Button size="sm" variant="secondary" icon={<Upload className="h-3.5 w-3.5" />} loading={m.isPending} onClick={() => ref.current?.click()}>{label}</Button>
      <input ref={ref} type="file" accept=".pdf,.png,.jpg,.jpeg" className="sr-only" onChange={(e) => { const file = e.target.files?.[0]; if (file) m.mutate(file); e.target.value = ""; }} />
      {m.error ? <p className="mt-1 max-w-[220px] text-[12px] text-bad">{(m.error as Error).message}</p> : null}
    </div>
  );
}

export default function ClaimDetails() {
  const { id } = useParams();
  const qc = useQueryClient();
  const key = ["claim", id];
  const { data: c, error, isLoading } = useQuery({ queryKey: key, queryFn: () => api.get<ClaimDetailsT>(`/claims/${id}`) });
  const [notice, setNotice] = useState<CheckResult | null>(null);
  const update = (next: ClaimDetailsT) => { qc.setQueryData(key, next); qc.invalidateQueries({ queryKey: ["claims"] }); setNotice(null); };

  const check = useMutation({
    mutationFn: () => api.send<CheckResult>("POST", `/claims/${id}/check`),
    onSuccess: async (r) => { await qc.invalidateQueries({ queryKey: key }); qc.invalidateQueries({ queryKey: ["claims"] }); setNotice(r); },
  });
  const submit = useMutation({ mutationFn: () => api.send<ClaimDetailsT>("POST", `/claims/${id}/submit`), onSuccess: update });
  const del = useMutation({
    mutationFn: (path: string) => api.send<ClaimDetailsT>("DELETE", path),
    onSuccess: update,
  });

  if (isLoading) return <Spinner />;
  if (!c) return <ErrorAlert error={error} />;
  const s = c.summary;
  const allDocs: DocumentInfo[] = [...c.checklist.flatMap((r) => r.uploaded), ...c.otherDocuments];
  const decided = s.status === "Approved" || s.status === "PartiallyApproved" || s.status === "Rejected";

  return (
    <>
      <PageHeader
        back={{ to: "/app/claims", label: "My claims" }}
        title={<span className="flex flex-wrap items-center gap-3">{s.number} <ClaimStatusBadge status={s.status} /></span>}
        subtitle={`${s.member} · ${s.hospital} · admitted ${date(s.admissionDate)}`}
        actions={<>
          {c.editable ? <ButtonLink to={`/app/claims/${s.id}/edit`} variant="secondary" icon={<Pencil className="h-4 w-4" />}>Edit details</ButtonLink> : null}
          {c.lastAssessedOn ? <ButtonLink to={`/app/claims/${s.id}/report`} variant="secondary" icon={<FileText className="h-4 w-4" />}>Readiness report</ButtonLink> : null}
          {c.editable ? <Button icon={<ShieldCheck className="h-4 w-4" />} loading={check.isPending} onClick={() => check.mutate()}>Check readiness</Button> : null}
        </>}
      />

      <div className="space-y-3">
        <ErrorAlert error={check.error ?? submit.error ?? del.error} />
        {notice ? <Alert tone={notice.status === "Ready" ? "ok" : notice.status === "NotEligible" ? "bad" : "warn"} title={notice.message} /> : null}
        {c.canSubmit ? (
          <Alert tone="ok" title="This claim is ready to submit">
            <div className="mt-2"><Button size="sm" icon={<Send className="h-3.5 w-3.5" />} loading={submit.isPending} onClick={() => submit.mutate()}>Submit to insurer</Button></div>
          </Alert>
        ) : null}
        {s.status === "Submitted" || s.status === "UnderReview" ? <Alert tone="info" title="With a verification officer">Submitted {dateTime(c.submittedOn)}. You'll see the decision here.</Alert> : null}
        {decided ? <Alert tone={s.status === "Rejected" ? "bad" : "ok"} title={s.status === "Rejected" ? "Claim rejected" : `Claim approved: ${inr(s.approved)}`}>{c.history[c.history.length - 1]?.remarks}</Alert> : null}
      </div>

      <div className="mt-5 grid gap-5 lg:grid-cols-[1fr_320px]">
        <div className="min-w-0 space-y-5">
          <Card>
            <div className="flex flex-col gap-6 sm:flex-row sm:items-center">
              <ScoreRing score={s.score} band={s.band} size={120} />
              <div className="grid flex-1 grid-cols-2 gap-4 md:grid-cols-4">
                <div><div className="text-[12px] font-medium text-ink-3">Final bill</div><div className="text-[18px] font-bold tabular">{inr(s.billTotal)}</div></div>
                <div><div className="text-[12px] font-medium text-ink-3">Claimed</div><div className="text-[18px] font-bold tabular">{inr(s.claimed)}</div></div>
                <div><div className="text-[12px] font-medium text-ink-3">{s.approved != null ? "Approved" : "Insurer pays (est.)"}</div><div className="text-[18px] font-bold text-ok tabular">{inr(s.approved ?? s.estimatedPayable)}</div></div>
                <div><div className="text-[12px] font-medium text-ink-3">You pay (est.)</div><div className="text-[18px] font-bold text-bad tabular">{inr(c.customerPays)}</div></div>
              </div>
            </div>
            <div className="mt-4 text-[12px] text-ink-3">{c.lastAssessedOn ? `Last checked ${dateTime(c.lastAssessedOn)}. The likelihood score is a guide, never a guarantee.` : "Not checked yet. Add bill lines and documents, then check readiness."}</div>
          </Card>

          <Card title="Bill lines" id="bill" padded={false} actions={<span className="text-[13px] text-ink-3 tabular">Lines {inr(c.billItemsTotal)} · bill {inr(s.billTotal)}</span>}>
            {c.billItems.length === 0 ? <p className="px-5 py-6 text-[14px] text-ink-3">No bill lines yet. Add each section of the hospital bill below.</p> : (
              <Table head={["Category", "Description", "Date", "Billed", "Payable", ""]} minWidth={720}>
                {c.billItems.map((b) => (
                  <tr key={b.id}>
                    <td className={`${td} font-medium`}>{b.category}{b.nonPayableItem ? <div className="text-[12px] font-normal text-warn">Non-payable: {b.nonPayableItem}</div> : null}</td>
                    <td className={`${td} text-ink-2`}>{b.description}{b.days ? <div className="text-[12px] text-ink-3">{b.days} days × {inr(b.ratePerDay)}</div> : null}</td>
                    <td className={`${td} whitespace-nowrap text-ink-2`}>{date(b.billDate)}</td>
                    <td className={`${td} tabular`}>{inr(b.billed)}</td>
                    <td className={`${td} tabular`}>{c.lastAssessedOn ? <>{inr(b.payable)}{b.deducted ? <div className="text-[12px] text-bad" title={b.deductionReason ?? ""}>−{inr(b.deducted)}</div> : null}</> : "—"}</td>
                    <td className={`${td} text-right`}>{c.editable ? <button onClick={() => del.mutate(`/claims/${s.id}/bill-items/${b.id}`)} className="rounded-md p-1.5 text-ink-3 hover:bg-bad-soft hover:text-bad" aria-label={`Delete ${b.description}`}><Trash2 className="h-4 w-4" /></button> : null}</td>
                  </tr>
                ))}
              </Table>
            )}
            {c.editable ? <AddBillLine claim={c} onSaved={update} /> : null}
          </Card>

          <Card title="Documents" padded={false} actions={<span className="text-[13px] text-ink-3">PDF, JPG or PNG · up to {c.maxFileSizeMb} MB</span>}>
            <ul className="divide-y divide-line">
              {c.checklist.map((row) => (
                <li key={row.docTypeId} className={`flex flex-wrap items-start justify-between gap-3 px-5 py-3.5 ${row.isMandatory && row.uploaded.length === 0 ? "bg-[#fffaeb]" : ""}`}>
                  <div className="min-w-0 flex-1">
                    <div className="flex flex-wrap items-center gap-2 text-[14px] font-medium">
                      {row.documentType}
                      <span className="text-[12px] font-normal text-ink-3">{row.isMandatory ? "Mandatory" : "Optional"}</span>
                    </div>
                    {row.uploaded.length === 0 ? <div className="mt-1 text-[13px] text-warn">{row.isMandatory ? "Missing" : "Not uploaded"}</div> : (
                      <ul className="mt-1.5 space-y-1.5">
                        {row.uploaded.map((d) => (
                          <li key={d.id} className="flex flex-wrap items-center gap-3 text-[13px]">
                            <DocumentLink doc={d} />
                            <QualityBadge quality={d.quality} remarks={d.remarks} />
                            {c.editable ? <button onClick={() => del.mutate(`/claims/${s.id}/documents/${d.id}`)} className="text-[12px] font-semibold text-bad hover:underline">Remove</button> : null}
                          </li>
                        ))}
                      </ul>
                    )}
                  </div>
                  {c.editable ? <UploadButton claimId={s.id} docTypeId={row.docTypeId} onSaved={update} label={row.uploaded.length ? "Add another" : "Upload"} /> : null}
                </li>
              ))}
              {c.otherDocuments.map((d) => (
                <li key={d.id} className="flex flex-wrap items-center gap-3 px-5 py-3 text-[13px]">
                  <span className="font-medium">{d.documentType}</span><DocumentLink doc={d} /><QualityBadge quality={d.quality} remarks={d.remarks} />
                </li>
              ))}
            </ul>
          </Card>

          {c.ruleResults.length ? (
            <Card title="Rule checks" padded={false} actions={<Link to={`/app/claims/${s.id}/report`} className="text-[13px] font-semibold text-brand hover:underline">Full report</Link>}>
              <ul className="divide-y divide-line">
                {[...c.ruleResults].filter((r) => !r.ruleName.startsWith("Payout.") || !r.passed)
                  .sort((a, b) => Number(a.passed) - Number(b.passed) || (a.severity === "Block" ? -1 : 0)).map((r, i) => <RuleRow key={i} r={r} />)}
              </ul>
            </Card>
          ) : null}
        </div>

        <aside className="space-y-5">
          <Card title="Details">
            <DefinitionList cols={1} items={[
              ["Policy", <Link key="p" to={`/app/policies/${c.policyId}`} className="text-brand hover:underline">{c.policyNumber}</Link>],
              ["Plan", c.planName],
              ["Type", spaced(s.type)],
              ["Diagnosis", s.diagnosis],
              ["Stay", `${dateTime(c.input.admissionDate)} → ${dateTime(c.input.dischargeDate)}`],
              ["Receipts total", inr(c.receiptsTotal)],
              ["Cover remaining", inr(c.remainingSumInsured)],
              ["Documents", `${allDocs.length} uploaded`],
            ]} />
          </Card>
          <Card title="Timeline"><History items={c.history} /></Card>
        </aside>
      </div>
    </>
  );
}
