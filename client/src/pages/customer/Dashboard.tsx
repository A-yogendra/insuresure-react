import { useQuery } from "@tanstack/react-query";
import { ClipboardList, Plus, ShieldPlus } from "lucide-react";
import { Link } from "react-router-dom";
import { ClaimStatusBadge } from "../../components/Domain";
import { Alert, ButtonLink, Card, EmptyState, ErrorAlert, PageHeader, Spinner, Stat, Table, td } from "../../components/ui";
import { api } from "../../lib/api";
import { date, inr } from "../../lib/format";
import type { ClaimListItem, PolicyListItem } from "../../lib/types";

type Dash = {
  name: string;
  activePolicies: { id: number; number: string; planName: string; endDate: string; sumInsured: number; remaining: number; members: number }[];
  pendingPayment: PolicyListItem[];
  recentClaims: ClaimListItem[];
  openClaims: number;
  approvedTotal: number;
  totalCover: number;
};

export default function CustomerDashboard() {
  const { data, error, isLoading } = useQuery({ queryKey: ["dashboard", "customer"], queryFn: () => api.get<Dash>("/dashboard/customer") });
  if (isLoading) return <Spinner />;
  if (!data) return <ErrorAlert error={error} />;
  const first = data.name.split(" ")[0];
  return (
    <>
      <PageHeader
        title={`Hello, ${first}`}
        subtitle="Your cover and claims at a glance."
        actions={<>
          <ButtonLink to="/plans" variant="secondary" icon={<ShieldPlus className="h-4 w-4" />}>Buy a policy</ButtonLink>
          {data.activePolicies.length ? <ButtonLink to="/app/claims/new" icon={<Plus className="h-4 w-4" />}>Raise a claim</ButtonLink> : null}
        </>}
      />
      {data.pendingPayment.map((p) => (
        <div key={p.id} className="mb-4">
          <Alert tone="warn" title={`${p.planName} is waiting for payment`}>
            Policy {p.number} is not active yet. <Link to={`/app/policies/${p.id}/pay`} className="font-semibold underline">Pay {inr(p.premium)} now</Link>.
          </Alert>
        </div>
      ))}
      <div className="grid gap-4 sm:grid-cols-3">
        <Stat label="Total cover" value={inr(data.totalCover)} hint={`${data.activePolicies.length} active ${data.activePolicies.length === 1 ? "policy" : "policies"}`} />
        <Stat label="Open claims" value={data.openClaims} hint="Not yet decided" />
        <Stat label="Approved so far" value={inr(data.approvedTotal)} tone="ok" />
      </div>

      <div className="mt-6 grid gap-5 lg:grid-cols-[1fr_1.3fr]">
        <Card title="Active cover" actions={<Link to="/app/policies" className="text-[13px] font-semibold text-brand hover:underline">All policies</Link>}>
          {data.activePolicies.length === 0 ? (
            <EmptyState icon={<ShieldPlus className="h-5 w-5" />} title="No active policy" action={<ButtonLink to="/plans" size="sm">Compare plans</ButtonLink>}>Buy a policy to raise claims.</EmptyState>
          ) : (
            <ul className="space-y-4">
              {data.activePolicies.map((p) => {
                const used = 1 - p.remaining / p.sumInsured;
                return (
                  <li key={p.id}>
                    <Link to={`/app/policies/${p.id}`} className="block rounded-lg border border-line p-4 transition-colors hover:border-brand">
                      <div className="flex items-baseline justify-between gap-3">
                        <span className="font-semibold">{p.planName}</span>
                        <span className="text-[12px] text-ink-3">until {date(p.endDate)}</span>
                      </div>
                      <div className="mt-0.5 text-[13px] text-ink-3">{p.number} · {p.members} {p.members === 1 ? "member" : "members"}</div>
                      <div className="mt-3 h-2 overflow-hidden rounded-full bg-bg"><div className="h-full rounded-full bg-brand" style={{ width: `${Math.max(2, (1 - used) * 100)}%` }} /></div>
                      <div className="mt-1.5 text-[13px] text-ink-2 tabular">{inr(p.remaining)} of {inr(p.sumInsured)} remaining</div>
                    </Link>
                  </li>
                );
              })}
            </ul>
          )}
        </Card>

        <Card title="Recent claims" actions={<Link to="/app/claims" className="text-[13px] font-semibold text-brand hover:underline">All claims</Link>} padded={false}>
          {data.recentClaims.length === 0 ? (
            <EmptyState icon={<ClipboardList className="h-5 w-5" />} title="No claims yet">After a hospital stay, raise a claim and check its readiness before submitting.</EmptyState>
          ) : (
            <Table head={["Claim", "Patient", "Status", "Estimate"]} minWidth={480}>
              {data.recentClaims.map((c) => (
                <tr key={c.id} className="hover:bg-[#f9fafb]">
                  <td className={td}><Link to={`/app/claims/${c.id}`} className="font-semibold text-brand hover:underline">{c.number}</Link><div className="text-[12px] text-ink-3">{c.diagnosis}</div></td>
                  <td className={td}>{c.member}</td>
                  <td className={td}><ClaimStatusBadge status={c.status} /></td>
                  <td className={`${td} tabular`}>{inr(c.approved ?? c.estimatedPayable)}</td>
                </tr>
              ))}
            </Table>
          )}
        </Card>
      </div>
    </>
  );
}
