import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState, type FormEvent } from "react";
import { useNavigate, useParams } from "react-router-dom";
import { Alert, Button, ButtonLink, Card, ErrorAlert, Field, PageHeader, SelectInput, Spinner, TextInput } from "../../components/ui";
import { api } from "../../lib/api";
import type { ClaimDetails, ClaimInput, ClaimMemberOption, ClaimType, Hospital, Option } from "../../lib/types";

const blank = { memberId: 0, hospitalId: 0, diseaseId: 0, claimType: "Illness" as ClaimType, admissionDate: "", dischargeDate: "", enteredBillTotal: "", enteredReceiptsTotal: "", claimedAmount: "" };

export default function ClaimForm() {
  const { id } = useParams();
  const editing = Boolean(id);
  const nav = useNavigate();
  const qc = useQueryClient();
  const members = useQuery({ queryKey: ["claim-members"], queryFn: () => api.get<ClaimMemberOption[]>("/claims/members") });
  const hospitals = useQuery({ queryKey: ["hospitals"], queryFn: () => api.get<Hospital[]>("/lookups/hospitals"), staleTime: Infinity });
  const diseases = useQuery({ queryKey: ["diseases"], queryFn: () => api.get<Option[]>("/lookups/diseases"), staleTime: Infinity });
  const existing = useQuery({ queryKey: ["claim", id], queryFn: () => api.get<ClaimDetails>(`/claims/${id}`), enabled: editing });

  const [f, setF] = useState<typeof blank | null>(editing ? null : blank);
  const form = f ?? (existing.data ? {
    ...existing.data.input,
    admissionDate: existing.data.input.admissionDate.slice(0, 16), dischargeDate: existing.data.input.dischargeDate.slice(0, 16),
    enteredBillTotal: String(existing.data.input.enteredBillTotal), enteredReceiptsTotal: String(existing.data.input.enteredReceiptsTotal), claimedAmount: String(existing.data.input.claimedAmount),
  } : null);
  const set = (k: keyof typeof blank) => (e: { target: { value: string } }) => setF({ ...(form ?? blank), [k]: e.target.value });

  const save = useMutation({
    mutationFn: () => {
      const body: ClaimInput = {
        memberId: Number(form!.memberId || members.data?.[0]?.memberId), hospitalId: Number(form!.hospitalId), diseaseId: Number(form!.diseaseId), claimType: form!.claimType,
        admissionDate: form!.admissionDate, dischargeDate: form!.dischargeDate, enteredBillTotal: Number(form!.enteredBillTotal),
        enteredReceiptsTotal: Number(form!.enteredReceiptsTotal), claimedAmount: Number(form!.claimedAmount),
      };
      return editing ? api.send<ClaimDetails>("PUT", `/claims/${id}`, body) : api.send<ClaimDetails>("POST", "/claims", body);
    },
    onSuccess: (c) => { qc.setQueryData(["claim", String(c.summary.id)], c); qc.invalidateQueries({ queryKey: ["claims"] }); nav(`/app/claims/${c.summary.id}`); },
  });

  if (members.isLoading || hospitals.isLoading || diseases.isLoading || (editing && existing.isLoading) || !form) return <Spinner />;
  if (members.data && members.data.length === 0)
    return (<><PageHeader title="Raise a claim" /><Alert tone="warn" title="You need an active policy first">Claims can only be raised against a paid policy. <ButtonLink to="/plans" size="sm" variant="secondary" className="ml-2">Compare plans</ButtonLink></Alert></>);

  const cities = [...new Set(hospitals.data?.map((h) => h.city))];
  const groups = [...new Set(diseases.data?.map((d) => d.group ?? "Other"))];
  return (
    <>
      <PageHeader back={editing ? { to: `/app/claims/${id}`, label: existing.data?.summary.number ?? "Claim" } : { to: "/app/claims", label: "My claims" }}
        title={editing ? "Edit claim details" : "Raise a claim"} subtitle={editing ? "Changes send a ready claim back for another readiness check." : "Start with the hospital stay. You'll add bill lines and documents next."} />
      <form onSubmit={(e: FormEvent) => { e.preventDefault(); save.mutate(); }} className="space-y-5">
        <ErrorAlert error={save.error} />
        <Card title="Patient and hospital">
          <div className="grid gap-4 sm:grid-cols-2">
            <SelectInput label="Patient" value={form.memberId || members.data?.[0]?.memberId} onChange={set("memberId")} required>
              {members.data?.map((m) => <option key={m.memberId} value={m.memberId}>{m.fullName} ({m.relationship}) · {m.planName}</option>)}
            </SelectInput>
            <SelectInput label="Claim type" value={form.claimType} onChange={set("claimType")}>
              <option value="Illness">Illness</option><option value="Accident">Accident</option><option value="DayCare">Day care (under 24 hours)</option>
            </SelectInput>
            <SelectInput label="Hospital" value={form.hospitalId || ""} onChange={set("hospitalId")} required>
              <option value="">Choose a hospital…</option>
              {cities.map((c) => <optgroup key={c} label={c}>{hospitals.data?.filter((h) => h.city === c).map((h) => <option key={h.id} value={h.id}>{h.name}{h.isNetwork ? " (network)" : ""}</option>)}</optgroup>)}
            </SelectInput>
            <SelectInput label="Diagnosis" value={form.diseaseId || ""} onChange={set("diseaseId")} required>
              <option value="">Choose a diagnosis…</option>
              {groups.map((g) => <optgroup key={g} label={g}>{diseases.data?.filter((d) => (d.group ?? "Other") === g).map((d) => <option key={d.id} value={d.id}>{d.label}</option>)}</optgroup>)}
            </SelectInput>
          </div>
        </Card>
        <Card title="Stay and amounts">
          <div className="grid gap-4 sm:grid-cols-2">
            <TextInput label="Admission" type="datetime-local" value={form.admissionDate} onChange={set("admissionDate")} required />
            <TextInput label="Discharge" type="datetime-local" value={form.dischargeDate} onChange={set("dischargeDate")} required />
            <TextInput label="Final bill total (₹)" type="number" min={0} step="0.01" value={form.enteredBillTotal} onChange={set("enteredBillTotal")} required hint="The total on the hospital's final bill." />
            <TextInput label="Payment receipts total (₹)" type="number" min={0} step="0.01" value={form.enteredReceiptsTotal} onChange={set("enteredReceiptsTotal")} required hint="What your receipts add up to." />
            <Field label="Amount you're claiming (₹)">
              <input className="input" type="number" min={1} step="0.01" value={form.claimedAmount} onChange={set("claimedAmount")} required />
            </Field>
          </div>
        </Card>
        <div className="flex justify-end gap-2">
          <ButtonLink to={editing ? `/app/claims/${id}` : "/app/claims"} variant="secondary">Cancel</ButtonLink>
          <Button type="submit" loading={save.isPending}>{editing ? "Save changes" : "Create claim"}</Button>
        </div>
      </form>
    </>
  );
}
