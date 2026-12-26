import type { ClaimStatus, PolicyStatus, ScoreBand } from "./types";

const inrFormat = new Intl.NumberFormat("en-IN", { style: "currency", currency: "INR", maximumFractionDigits: 0 });
const inrExact = new Intl.NumberFormat("en-IN", { style: "currency", currency: "INR", maximumFractionDigits: 2 });

export const inr = (v: number | null | undefined, exact = false) => (v == null ? "—" : (exact ? inrExact : inrFormat).format(v));
export const lakh = (v: number) => (v >= 100000 ? `₹${(v / 100000).toLocaleString("en-IN", { maximumFractionDigits: 1 })} lakh` : inr(v));

export const date = (s: string | null | undefined) =>
  s ? new Date(s.length === 10 ? `${s}T00:00:00` : s).toLocaleDateString("en-IN", { day: "numeric", month: "short", year: "numeric" }) : "—";
export const dateTime = (s: string | null | undefined) =>
  s ? new Date(s).toLocaleString("en-IN", { day: "numeric", month: "short", year: "numeric", hour: "numeric", minute: "2-digit" }) : "—";

export const spaced = (s: string) => s.replace(/(?<=[a-z])(?=[A-Z])/g, " ");

export const claimStatusLabel: Record<ClaimStatus, string> = {
  Draft: "Draft", ActionRequired: "Action required", Ready: "Ready to submit", NotEligible: "Not eligible", Submitted: "Submitted",
  UnderReview: "Under review", Approved: "Approved", PartiallyApproved: "Partially approved", Rejected: "Rejected",
};

export type Tone = "neutral" | "ok" | "warn" | "bad" | "info" | "violet" | "brand";

export const claimTone: Record<ClaimStatus, Tone> = {
  Draft: "neutral", ActionRequired: "warn", Ready: "ok", NotEligible: "bad", Submitted: "info", UnderReview: "violet",
  Approved: "ok", PartiallyApproved: "brand", Rejected: "bad",
};
export const policyTone: Record<PolicyStatus, Tone> = { Active: "ok", PendingPayment: "warn", Expired: "neutral", Lapsed: "bad" };
export const policyStatusLabel: Record<PolicyStatus, string> = { Active: "Active", PendingPayment: "Awaiting payment", Expired: "Expired", Lapsed: "Lapsed" };
export const bandTone: Record<ScoreBand, Tone> = { High: "ok", Medium: "warn", Low: "bad", NotEligible: "bad" };

export const today = () => new Date().toISOString().slice(0, 10);
export const kb = (bytes: number) => (bytes > 1024 * 1024 ? `${(bytes / 1024 / 1024).toFixed(1)} MB` : `${Math.max(1, Math.round(bytes / 1024))} KB`);
