import { useQuery } from "@tanstack/react-query";
import { Plus, Trash2, X } from "lucide-react";
import { useId } from "react";
import { api } from "../lib/api";
import type { MemberInput, Option, Relationship } from "../lib/types";
import { Button, Field } from "./ui";

const relationships: Relationship[] = ["Self", "Spouse", "Son", "Daughter", "Father", "Mother"];

export function MembersEditor({ members, onChange, allowRemoveFirst = false }: { members: MemberInput[]; onChange: (m: MemberInput[]) => void; allowRemoveFirst?: boolean }) {
  const { data: diseases } = useQuery({ queryKey: ["diseases", "conditions"], queryFn: () => api.get<Option[]>("/lookups/diseases?conditions=true"), staleTime: Infinity });
  const uid = useId();
  const update = (i: number, patch: Partial<MemberInput>) => onChange(members.map((m, j) => (j === i ? { ...m, ...patch } : m)));
  const groups = [...new Set(diseases?.map((d) => d.group ?? "Other"))];

  return (
    <div className="space-y-4">
      {members.map((m, i) => (
        <div key={i} className="rounded-lg border border-line p-4">
          <div className="mb-3 flex items-center justify-between">
            <span className="text-[13px] font-semibold text-ink-3">Member {i + 1}</span>
            {(i > 0 || allowRemoveFirst) && (
              <button type="button" onClick={() => onChange(members.filter((_, j) => j !== i))} className="inline-flex items-center gap-1 rounded-md px-2 py-1 text-[13px] font-semibold text-bad hover:bg-bad-soft">
                <Trash2 className="h-3.5 w-3.5" aria-hidden /> Remove
              </button>
            )}
          </div>
          <div className="grid gap-3 sm:grid-cols-[1.4fr_1fr_0.8fr_0.9fr]">
            <Field label="Full name">
              <input className="input" value={m.fullName} onChange={(e) => update(i, { fullName: e.target.value })} required />
            </Field>
            <Field label="Date of birth">
              <input className="input" type="date" value={m.dateOfBirth} onChange={(e) => update(i, { dateOfBirth: e.target.value })} required />
            </Field>
            <Field label="Gender">
              <select className="input" value={m.gender} onChange={(e) => update(i, { gender: e.target.value as MemberInput["gender"] })}>
                <option>Female</option><option>Male</option><option>Other</option>
              </select>
            </Field>
            <Field label="Relationship">
              <select className="input" value={m.relationship} onChange={(e) => update(i, { relationship: e.target.value as Relationship })}>
                {relationships.map((r) => <option key={r}>{r}</option>)}
              </select>
            </Field>
          </div>
          <div className="mt-3">
            <Field htmlFor={`${uid}-c${i}`} label="Pre-existing conditions" hint="Declaring a condition is required by law; it's covered after the plan's pre-existing waiting period.">
              <div className="flex flex-wrap items-center gap-2">
                {m.diseaseIds.map((id) => (
                  <span key={id} className="inline-flex items-center gap-1 rounded-full bg-brand-soft py-1 pl-3 pr-1.5 text-[13px] font-medium text-brand">
                    {diseases?.find((d) => d.id === id)?.label ?? id}
                    <button type="button" onClick={() => update(i, { diseaseIds: m.diseaseIds.filter((x) => x !== id) })} className="rounded-full p-0.5 hover:bg-brand/10" aria-label="Remove condition">
                      <X className="h-3.5 w-3.5" />
                    </button>
                  </span>
                ))}
                <select
                  id={`${uid}-c${i}`}
                  className="input max-w-xs"
                  value=""
                  aria-label={`Add a condition for member ${i + 1}`}
                  onChange={(e) => e.target.value && update(i, { diseaseIds: [...m.diseaseIds, Number(e.target.value)] })}
                >
                  <option value="">{m.diseaseIds.length ? "Add another…" : "None. Add a condition…"}</option>
                  {groups.map((g) => (
                    <optgroup key={g} label={g}>
                      {diseases?.filter((d) => (d.group ?? "Other") === g && !m.diseaseIds.includes(d.id)).map((d) => <option key={d.id} value={d.id}>{d.label}</option>)}
                    </optgroup>
                  ))}
                </select>
              </div>
            </Field>
          </div>
        </div>
      ))}
      <Button type="button" variant="secondary" size="sm" icon={<Plus className="h-4 w-4" />} onClick={() => onChange([...members, { fullName: "", dateOfBirth: "", gender: "Female", relationship: "Spouse", diseaseIds: [] }])}>
        Add member
      </Button>
    </div>
  );
}
