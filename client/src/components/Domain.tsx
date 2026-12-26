import { AlertTriangle, CheckCircle2, FileDown, Info, Paperclip, XCircle } from "lucide-react";
import { useState } from "react";
import { api } from "../lib/api";
import { bandTone, claimStatusLabel, claimTone, dateTime, inr, kb, policyStatusLabel, policyTone, spaced } from "../lib/format";
import type { ClaimStatus, DocumentInfo, PolicyStatus, ReadinessReport, ScoreBand, StatusHistory } from "../lib/types";
import { Badge, Button, Card, DefinitionList, Table, td } from "./ui";

export const ClaimStatusBadge = ({ status }: { status: ClaimStatus }) => <Badge tone={claimTone[status]}>{claimStatusLabel[status]}</Badge>;
export const PolicyStatusBadge = ({ status }: { status: PolicyStatus }) => <Badge tone={policyTone[status]}>{policyStatusLabel[status]}</Badge>;
export const BandBadge = ({ band, score }: { band: ScoreBand | null; score?: number | null }) =>
  band ? <Badge tone={bandTone[band]}>{score != null ? `${score} · ` : ""}{spaced(band)}</Badge> : <span className="text-ink-3">—</span>;

/** Likelihood score 0–95 as a ring. */
export function ScoreRing({ score, band, size = 132 }: { score: number | null; band: ScoreBand | null; size?: number }) {
  const r = 52;
  const c = 2 * Math.PI * r;
  const pct = score == null ? 0 : Math.min(score, 95) / 95;
  const color = band === "High" ? "#067647" : band === "Medium" ? "#dc6803" : band ? "#d92d20" : "#d0d5dd";
  return (
    <div className="relative" style={{ width: size, height: size }}>
      <svg viewBox="0 0 120 120" className="h-full w-full -rotate-90" aria-hidden="true">
        <circle cx="60" cy="60" r={r} fill="none" stroke="#f2f4f7" strokeWidth="12" />
        <circle cx="60" cy="60" r={r} fill="none" stroke={color} strokeWidth="12" strokeLinecap="round" strokeDasharray={c} strokeDashoffset={c * (1 - pct)} style={{ transition: "stroke-dashoffset .8s cubic-bezier(.16,1,.3,1)" }} />
      </svg>
      <div className="absolute inset-0 grid place-items-center text-center">
        <div>
          <div className="text-[32px] font-bold leading-none tracking-[-0.03em] tabular">{score ?? "—"}</div>
          <div className="mt-1 text-[11px] font-medium uppercase tracking-[0.06em] text-ink-3">of 95</div>
        </div>
      </div>
      <span className="sr-only">Likelihood score {score ?? "not checked"} out of 95</span>
    </div>
  );
}

const markIcon = {
  Passed: <CheckCircle2 className="h-4 w-4 text-ok" aria-label="Passed" />,
  Failed: <XCircle className="h-4 w-4 text-bad" aria-label="Failed" />,
  Warning: <AlertTriangle className="h-4 w-4 text-warn" aria-label="Warning" />,
  Info: <Info className="h-4 w-4 text-info" aria-label="Information" />,
};

export function DocumentLink({ doc }: { doc: DocumentInfo }) {
  const [busy, setBusy] = useState(false);
  return (
    <button
      onClick={async () => {
        setBusy(true);
        try {
          await api.openFile(`/documents/${doc.id}`);
        } finally {
          setBusy(false);
        }
      }}
      className="inline-flex max-w-full items-center gap-1.5 text-left font-medium text-brand hover:underline disabled:opacity-60"
      disabled={busy}
    >
      <Paperclip className="h-3.5 w-3.5 shrink-0" aria-hidden />
      <span className="truncate">{doc.fileName}</span>
      <span className="shrink-0 text-[12px] font-normal text-ink-3">{kb(doc.sizeBytes)}</span>
    </button>
  );
}

export function QualityBadge({ quality, remarks }: { quality: DocumentInfo["quality"] | null; remarks?: string | null }) {
  if (!quality) return null;
  return (
    <span className="inline-flex flex-wrap items-center gap-2">
      <Badge tone={quality === "Ok" ? "ok" : quality === "Poor" ? "bad" : "neutral"}>{quality === "NotChecked" ? "Not checked" : quality === "Ok" ? "Clear" : "Poor quality"}</Badge>
      {quality === "Poor" && remarks ? <span className="text-[12px] text-bad">{remarks}</span> : null}
    </span>
  );
}

export function History({ items }: { items: StatusHistory[] }) {
  return (
    <ol className="relative space-y-4 border-l border-line pl-5">
      {items.map((h, i) => (
        <li key={i} className="relative">
          <span className="absolute -left-[25px] top-1.5 h-2.5 w-2.5 rounded-full border-2 border-surface bg-brand" aria-hidden />
          <div className="flex flex-wrap items-center gap-2">
            <ClaimStatusBadge status={h.to} />
            <span className="text-[12px] text-ink-3">{dateTime(h.changedOn)}</span>
          </div>
          <div className="mt-1 text-[13px] text-ink-2">
            {h.changedBy}
            {h.remarks ? <span className="text-ink-3"> · {h.remarks}</span> : null}
          </div>
        </li>
      ))}
    </ol>
  );
}

/** Section 9 readiness report: shared by the customer report page and the officer review screen. */
export function ReadinessReportView({ report, pdfPath }: { report: ReadinessReport; pdfPath?: string }) {
  const [downloading, setDownloading] = useState(false);
  return (
    <div className="space-y-5">
      <Card>
        <div className="flex flex-col gap-6 md:flex-row md:items-center">
          <ScoreRing score={report.score} band={report.band} />
          <div className="min-w-0 flex-1">
            <div className="flex flex-wrap items-center gap-2">
              <ClaimStatusBadge status={report.status} />
              {report.eligibility ? <Badge tone={report.eligibility === "Eligible" ? "ok" : report.eligibility === "NotEligible" ? "bad" : "warn"}>{spaced(report.eligibility)}</Badge> : null}
              {report.band ? <BandBadge band={report.band} /> : null}
              {pdfPath ? (
                <Button
                  variant="secondary"
                  className="ml-auto"
                  icon={<FileDown className="h-4 w-4" />}
                  loading={downloading}
                  onClick={async () => {
                    setDownloading(true);
                    try {
                      await api.openFile(pdfPath, `Readiness-${report.claimNumber}.pdf`);
                    } finally {
                      setDownloading(false);
                    }
                  }}
                >
                  Download PDF
                </Button>
              ) : null}
            </div>
            <div className="mt-4 grid grid-cols-[repeat(auto-fit,minmax(8.5rem,1fr))] gap-4">
              <div>
                <div className="text-[12px] font-medium text-ink-3">Final bill</div>
                <div className="text-[20px] font-bold tabular">{inr(report.billTotal)}</div>
              </div>
              <div>
                <div className="text-[12px] font-medium text-ink-3">{report.approvedAmount != null ? "Approved" : "Insurer pays (estimate)"}</div>
                <div className="text-[20px] font-bold text-ok tabular">{inr(report.approvedAmount ?? report.insurerPays)}</div>
              </div>
              <div>
                <div className="text-[12px] font-medium text-ink-3">You pay</div>
                <div className="text-[20px] font-bold text-bad tabular">{inr(report.customerPays)}</div>
              </div>
            </div>
            <div className="mt-3 text-[12px] text-ink-3">{report.assessedOn ? `Assessed ${dateTime(report.assessedOn)}` : "Not assessed yet"}</div>
          </div>
        </div>
        {report.roomTip ? (
          <div className="mt-5 rounded-lg bg-[#fffaeb] px-4 py-3 text-[14px] text-[#93370d]">
            <span className="font-semibold">Room-choice tip: </span>
            {report.roomTip}
          </div>
        ) : null}
      </Card>

      <Card title="Claim">
        <DefinitionList
          cols={3}
          items={[
            ["Claim", report.claimNumber],
            ["Policy", `${report.policyNumber} · ${report.planName}`],
            ["Patient", `${report.memberName} (${report.relationship})`],
            ["Hospital", report.hospital],
            ["Diagnosis", report.diagnosis],
            ["Stay", `${dateTime(report.admissionDate)} → ${dateTime(report.dischargeDate)}`],
          ]}
        />
      </Card>

      {report.actionItems.length ? (
        <Card title="What to do next">
          <ol className="space-y-2">
            {report.actionItems.map((a, i) => (
              <li key={i} className="flex gap-3 text-[14px]">
                <span className="grid h-6 w-6 shrink-0 place-items-center rounded-full bg-warn-soft text-[12px] font-bold text-warn">{i + 1}</span>
                <span className="pt-0.5">{a}</span>
              </li>
            ))}
          </ol>
        </Card>
      ) : null}

      <Card title="Eligibility and rule checks" padded={false}>
        <ul className="divide-y divide-line">
          {report.rules.map((r, i) => (
            <li key={i} className="flex gap-3 px-5 py-3 text-[14px]">
              <span className="mt-0.5">{markIcon[r.mark]}</span>
              <span className="flex-1">{r.message}</span>
              {r.scoreImpact ? <span className="text-[13px] font-semibold text-bad tabular">{r.scoreImpact}</span> : null}
            </li>
          ))}
        </ul>
      </Card>

      <Card title="Documents" padded={false}>
        <Table head={["Document", "Required", "Status", "Quality"]} minWidth={560}>
          {report.documents.map((d, i) => (
            <tr key={i} className={!d.uploaded && d.requirement === "Mandatory" ? "bg-[#fffaeb]" : ""}>
              <td className={td}>{d.documentType}</td>
              <td className={`${td} text-ink-2`}>{d.requirement}</td>
              <td className={td}>{d.uploaded ? <span className="text-ink-2">{d.fileName}</span> : <span className="font-semibold text-warn">Missing</span>}</td>
              <td className={td}><QualityBadge quality={d.quality} remarks={d.remarks} /></td>
            </tr>
          ))}
        </Table>
      </Card>

      <Card title="Payout estimate" padded={false}>
        <Table head={["Category", "Description", "Billed", "Payable", "Deducted", "Reason"]} minWidth={760}>
          {report.lines.map((l, i) => (
            <tr key={i}>
              <td className={`${td} font-medium`}>{l.category}</td>
              <td className={`${td} text-ink-2`}>{l.description}</td>
              <td className={`${td} tabular`}>{inr(l.billed)}</td>
              <td className={`${td} tabular`}>{inr(l.payable)}</td>
              <td className={`${td} tabular ${l.deducted ? "text-bad" : ""}`}>{inr(l.deducted)}</td>
              <td className={`${td} text-[13px] text-ink-3`}>{l.reason ?? ""}</td>
            </tr>
          ))}
          <tr className="bg-[#f9fafb] font-semibold">
            <td className={td} colSpan={2}>Line totals</td>
            <td className={`${td} tabular`}>{inr(report.linesBilled)}</td>
            <td className={`${td} tabular`}>{inr(report.linesPayable)}</td>
            <td className={`${td} tabular`}>{inr(report.linesDeducted)}</td>
            <td className={td} />
          </tr>
        </Table>
        {report.claimLevelSteps.length ? (
          <div className="border-t border-line px-5 py-4">
            <div className="mb-2 text-[13px] font-semibold">Claim-level steps</div>
            <ul className="list-disc space-y-1 pl-5 text-[14px] text-ink-2">
              {report.claimLevelSteps.map((s, i) => (
                <li key={i}>{s}</li>
              ))}
            </ul>
          </div>
        ) : null}
      </Card>

      <p className="text-[13px] italic text-ink-3">Preliminary assessment only. Final decision rests with the insurer.</p>
    </div>
  );
}
