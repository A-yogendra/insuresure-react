import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { ChevronLeft, ChevronRight, Pencil, Plus, Search, Trash2 } from "lucide-react";
import { useState, type FormEvent } from "react";
import { Link, useParams } from "react-router-dom";
import { Badge, Button, ButtonLink, Card, Dialog, ErrorAlert, Field, PageHeader, Spinner, Stat, Table, td } from "../../components/ui";
import { api } from "../../lib/api";
import { claimStatusLabel, claimTone, dateTime, inr } from "../../lib/format";
import type { AuditLog, ClaimStatus, FieldSchema, Row, TableInfo, TablePage } from "../../lib/types";

type Dash = { counts: Record<string, number>; claimsByStatus: Record<string, number>; recentAudit: AuditLog[]; approvedTotal: number };

function AuditTable({ logs }: { logs: AuditLog[] }) {
  return (
    <Table head={["When", "Who", "Action", "Record", "Details"]} minWidth={800}>
      {logs.map((l) => (
        <tr key={l.id}>
          <td className={`${td} whitespace-nowrap text-ink-2`}>{dateTime(l.timestamp)}</td>
          <td className={td}>{l.user ?? "System"}</td>
          <td className={td}><Badge tone={l.action === "Delete" ? "bad" : l.action === "Create" ? "ok" : "info"}>{l.action}</Badge></td>
          <td className={`${td} whitespace-nowrap`}>{l.entity} <span className="text-ink-3">#{l.entityId}</span></td>
          <td className={`${td} max-w-[380px] truncate text-[12px] text-ink-3`} title={l.details ?? ""}>{l.details}</td>
        </tr>
      ))}
    </Table>
  );
}

export function AdminDashboard() {
  const { data, error, isLoading } = useQuery({ queryKey: ["dashboard", "admin"], queryFn: () => api.get<Dash>("/dashboard/admin") });
  if (isLoading) return <Spinner />;
  if (!data) return <ErrorAlert error={error} />;
  const total = Object.values(data.claimsByStatus).reduce((a, b) => a + b, 0) || 1;
  return (
    <>
      <PageHeader title="Administration" subtitle="Platform activity and the rules behind every assessment." actions={<ButtonLink to="/admin/tables">Edit rules</ButtonLink>} />
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <Stat label="Customers" value={data.counts.Customers} />
        <Stat label="Policies" value={data.counts.Policies} />
        <Stat label="Claims" value={data.counts.Claims} />
        <Stat label="Paid out" value={inr(data.approvedTotal)} tone="ok" />
      </div>
      <div className="mt-5 grid gap-5 lg:grid-cols-[1fr_1.6fr]">
        <Card title="Claims by status">
          <ul className="space-y-3">
            {Object.entries(data.claimsByStatus).sort((a, b) => b[1] - a[1]).map(([s, n]) => (
              <li key={s}>
                <div className="flex justify-between text-[14px]"><Badge tone={claimTone[s as ClaimStatus]}>{claimStatusLabel[s as ClaimStatus]}</Badge><span className="tabular text-ink-2">{n}</span></div>
                <div className="mt-1.5 h-1.5 overflow-hidden rounded-full bg-bg"><div className="h-full rounded-full bg-brand" style={{ width: `${(n / total) * 100}%` }} /></div>
              </li>
            ))}
          </ul>
        </Card>
        <Card title="Recent changes" actions={<Link to="/admin/audit" className="text-[13px] font-semibold text-brand hover:underline">Full audit log</Link>} padded={false}>
          {data.recentAudit.length ? <AuditTable logs={data.recentAudit} /> : <p className="px-5 py-6 text-[14px] text-ink-3">No changes recorded yet.</p>}
        </Card>
      </div>
    </>
  );
}

export function TablesIndex() {
  const { data, error, isLoading } = useQuery({ queryKey: ["admin-tables"], queryFn: () => api.get<TableInfo[]>("/admin/tables") });
  return (
    <>
      <PageHeader title="Rules & reference data" subtitle="Every table the premium calculator, eligibility engine and payout engine read from." />
      {isLoading ? <Spinner /> : <ErrorAlert error={error} />}
      <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
        {data?.map((t) => (
          <Link key={t.name} to={`/admin/tables/${t.name}`} className="group rounded-xl border border-line bg-surface p-5 shadow-[var(--shadow-card)] transition-colors hover:border-brand">
            <div className="flex items-baseline justify-between gap-3"><h2 className="font-semibold group-hover:text-brand">{t.title}</h2><span className="text-[13px] text-ink-3 tabular">{t.rows} rows</span></div>
            <p className="mt-1.5 text-[13px] leading-relaxed text-ink-2">{t.description}</p>
          </Link>
        ))}
      </div>
    </>
  );
}

function FieldEditor({ f, value, onChange, disabled }: { f: FieldSchema; value: unknown; onChange: (v: unknown) => void; disabled?: boolean }) {
  const v = value == null ? "" : String(value);
  if (f.editor === "checkbox")
    return <label className="flex items-center gap-2 pt-6 text-[14px] font-medium"><input type="checkbox" className="h-4 w-4 accent-brand" checked={value === true || value === "true"} onChange={(e) => onChange(e.target.checked)} disabled={disabled} />{f.label}</label>;
  const control =
    f.editor === "select" ? (
      <select className="input" value={v} onChange={(e) => onChange(e.target.value)} required={f.required} disabled={disabled}>
        <option value="">{f.nullable ? "None" : "Choose…"}</option>
        {f.options.map((o) => <option key={o.value} value={o.value}>{o.label}</option>)}
      </select>
    ) : f.editor === "textarea" ? (
      <textarea className="input min-h-[80px]" value={v} onChange={(e) => onChange(e.target.value)} required={f.required} disabled={disabled} />
    ) : (
      <input className="input" type={f.editor === "number" || f.editor === "decimal" ? "number" : f.editor === "date" ? "date" : "text"} step={f.editor === "decimal" ? "0.01" : undefined}
        value={v} onChange={(e) => onChange(e.target.value)} required={f.required} disabled={disabled} />
    );
  return <Field label={f.label + (f.required ? "" : " (optional)")} hint={f.help ?? undefined}>{control}</Field>;
}

export function TablePageView() {
  const { name } = useParams();
  const qc = useQueryClient();
  const [page, setPage] = useState(1);
  const [q, setQ] = useState("");
  const [search, setSearch] = useState("");
  const [editing, setEditing] = useState<{ key: string | null; values: Record<string, unknown> } | null>(null);
  const [deleting, setDeleting] = useState<Row | null>(null);
  const qs = new URLSearchParams({ page: String(page), ...(search ? { q: search } : {}) });
  const { data, error, isLoading } = useQuery({ queryKey: ["admin-table", name, qs.toString()], queryFn: () => api.get<TablePage>(`/admin/tables/${name}?${qs}`), placeholderData: keepPreviousData });

  const refresh = () => qc.invalidateQueries({ queryKey: ["admin-table", name] });
  const save = useMutation({
    mutationFn: () => (editing!.key ? api.send<Row>("PUT", `/admin/tables/${name}/${encodeURIComponent(editing!.key)}`, editing!.values) : api.send<Row>("POST", `/admin/tables/${name}`, editing!.values)),
    onSuccess: () => { setEditing(null); refresh(); qc.invalidateQueries({ queryKey: ["admin-tables"] }); },
  });
  const remove = useMutation({
    mutationFn: (key: string) => api.send("DELETE", `/admin/tables/${name}/${encodeURIComponent(key)}`),
    onSuccess: () => { setDeleting(null); refresh(); qc.invalidateQueries({ queryKey: ["admin-tables"] }); },
  });

  if (isLoading) return <Spinner />;
  if (!data) return <ErrorAlert error={error} />;
  const schema = data.schema;
  const cols = schema.fields.filter((f) => f.inList);
  const blank = Object.fromEntries(schema.fields.map((f) => [f.name, f.editor === "checkbox" ? false : null]));

  return (
    <>
      <PageHeader back={{ to: "/admin/tables", label: "Rules & reference data" }} title={schema.title} subtitle={schema.description}
        actions={<Button icon={<Plus className="h-4 w-4" />} onClick={() => { save.reset(); setEditing({ key: null, values: blank }); }}>Add record</Button>} />
      <Card padded={false}>
        <div className="flex flex-wrap items-center justify-between gap-3 border-b border-line p-4">
          <form onSubmit={(e: FormEvent) => { e.preventDefault(); setPage(1); setSearch(q.trim()); }} className="relative w-full max-w-xs">
            <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-ink-3" aria-hidden />
            <input className="input pl-9" placeholder="Search" value={q} onChange={(e) => setQ(e.target.value)} aria-label={`Search ${schema.title}`} />
          </form>
          <span className="text-[13px] text-ink-3 tabular">{data.total} {data.total === 1 ? "record" : "records"}</span>
        </div>
        <Table head={[...cols.map((c) => c.label), ""]} minWidth={Math.max(640, cols.length * 130)}>
          {data.rows.map((r) => (
            <tr key={r.key} className="hover:bg-[#f9fafb]">
              {cols.map((c, i) => <td key={c.name} className={`${td} ${i === 0 ? "font-medium" : "text-ink-2"} ${c.editor === "decimal" || c.editor === "number" ? "tabular" : ""}`}>{r.display[c.name]}</td>)}
              <td className={`${td} whitespace-nowrap text-right`}>
                <button onClick={() => { save.reset(); setEditing({ key: r.key, values: { ...r.values } }); }} className="rounded-md p-1.5 text-ink-3 hover:bg-bg hover:text-ink" aria-label="Edit"><Pencil className="h-4 w-4" /></button>
                <button onClick={() => { remove.reset(); setDeleting(r); }} className="rounded-md p-1.5 text-ink-3 hover:bg-bad-soft hover:text-bad" aria-label="Delete"><Trash2 className="h-4 w-4" /></button>
              </td>
            </tr>
          ))}
        </Table>
        {data.pages > 1 ? (
          <div className="flex items-center justify-end gap-2 border-t border-line p-3 text-[13px]">
            <Button variant="secondary" size="sm" disabled={page <= 1} onClick={() => setPage(page - 1)} icon={<ChevronLeft className="h-4 w-4" />}>Previous</Button>
            <span className="px-2 text-ink-2 tabular">Page {data.page} of {data.pages}</span>
            <Button variant="secondary" size="sm" disabled={page >= data.pages} onClick={() => setPage(page + 1)}>Next <ChevronRight className="h-4 w-4" /></Button>
          </div>
        ) : null}
      </Card>

      <Dialog open={Boolean(editing)} onClose={() => setEditing(null)} title={editing?.key ? `Edit ${schema.title.toLowerCase()} record` : `New ${schema.title.toLowerCase()} record`} wide
        footer={<><Button variant="secondary" onClick={() => setEditing(null)}>Cancel</Button><Button loading={save.isPending} onClick={() => save.mutate()}>Save</Button></>}>
        {editing ? (
          <form onSubmit={(e: FormEvent) => { e.preventDefault(); save.mutate(); }} className="space-y-4">
            <ErrorAlert error={save.error} />
            <div className="grid gap-4 sm:grid-cols-2">
              {schema.fields.map((f) => (
                <div key={f.name} className={f.editor === "textarea" ? "sm:col-span-2" : ""}>
                  <FieldEditor f={f} value={editing.values[f.name]} disabled={f.keyField && Boolean(editing.key)} onChange={(v) => setEditing({ ...editing, values: { ...editing.values, [f.name]: v } })} />
                </div>
              ))}
            </div>
          </form>
        ) : null}
      </Dialog>

      <Dialog open={Boolean(deleting)} onClose={() => setDeleting(null)} title="Delete this record?"
        footer={<><Button variant="secondary" onClick={() => setDeleting(null)}>Cancel</Button><Button variant="danger" loading={remove.isPending} onClick={() => deleting && remove.mutate(deleting.key)}>Delete</Button></>}>
        <div className="space-y-4">
          <ErrorAlert error={remove.error} />
          <dl className="grid gap-2 text-[14px]">{cols.map((c) => <div key={c.name} className="flex justify-between gap-4"><dt className="text-ink-3">{c.label}</dt><dd className="text-right font-medium">{deleting?.display[c.name]}</dd></div>)}</dl>
          <p className="text-[13px] text-ink-3">Records used by policies or claims can't be deleted. The change is recorded in the audit log.</p>
        </div>
      </Dialog>
    </>
  );
}

export function Audit() {
  const { data, error, isLoading } = useQuery({ queryKey: ["audit"], queryFn: () => api.get<AuditLog[]>("/admin/audit") });
  return (
    <>
      <PageHeader title="Audit log" subtitle="Every change to rules, reference data and claim decisions, newest first." />
      {isLoading ? <Spinner /> : <ErrorAlert error={error} />}
      {data ? <Card padded={false}>{data.length ? <AuditTable logs={data} /> : <p className="px-5 py-6 text-[14px] text-ink-3">Nothing recorded yet.</p>}</Card> : null}
    </>
  );
}
