import { useQuery } from "@tanstack/react-query";
import { ClipboardList, Plus } from "lucide-react";
import { Link } from "react-router-dom";
import { BandBadge, ClaimStatusBadge } from "../../components/Domain";
import { ButtonLink, Card, EmptyState, ErrorAlert, PageHeader, Spinner, Table, td } from "../../components/ui";
import { api } from "../../lib/api";
import { date, inr, spaced } from "../../lib/format";
import type { ClaimListItem } from "../../lib/types";

export default function Claims() {
  const { data, error, isLoading } = useQuery({ queryKey: ["claims"], queryFn: () => api.get<ClaimListItem[]>("/claims") });
  return (
    <>
      <PageHeader title="My claims" subtitle="Check a claim's readiness before you submit it to the insurer." actions={<ButtonLink to="/app/claims/new" icon={<Plus className="h-4 w-4" />}>Raise a claim</ButtonLink>} />
      {isLoading ? <Spinner /> : <ErrorAlert error={error} />}
      {data ? (
        <Card padded={false}>
          {data.length === 0 ? (
            <EmptyState icon={<ClipboardList className="h-5 w-5" />} title="No claims yet" action={<ButtonLink to="/app/claims/new" size="sm">Raise a claim</ButtonLink>}>
              Add the hospital stay, bill lines and documents, then check how ready the claim is.
            </EmptyState>
          ) : (
            <Table head={["Claim", "Patient", "Hospital", "Admitted", "Bill", "Score", "Estimate", "Status"]} minWidth={980}>
              {data.map((c) => (
                <tr key={c.id} className="hover:bg-[#f9fafb]">
                  <td className={td}><Link to={`/app/claims/${c.id}`} className="font-semibold text-brand hover:underline">{c.number}</Link><div className="text-[12px] text-ink-3">{spaced(c.type)} · {c.diagnosis}</div></td>
                  <td className={td}>{c.member}</td>
                  <td className={`${td} text-ink-2`}>{c.hospital}</td>
                  <td className={`${td} whitespace-nowrap text-ink-2`}>{date(c.admissionDate)}</td>
                  <td className={`${td} tabular`}>{inr(c.billTotal)}</td>
                  <td className={td}><BandBadge band={c.band} score={c.score} /></td>
                  <td className={`${td} tabular`}>{inr(c.approved ?? c.estimatedPayable)}</td>
                  <td className={td}><ClaimStatusBadge status={c.status} /></td>
                </tr>
              ))}
            </Table>
          )}
        </Card>
      ) : null}
    </>
  );
}
