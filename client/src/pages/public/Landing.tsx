import { ArrowRight, BadgeCheck, FileSearch, ScanLine, ShieldCheck, Stethoscope, UserCheck } from "lucide-react";
import { Link } from "react-router-dom";
import { PublicHeader } from "../../components/Shell";
import { ButtonLink } from "../../components/ui";
import { homeFor, useAuth } from "../../lib/auth";

function SampleReport() {
  const rules: [string, "ok" | "warn"][] = [
    ["Policy active on the admission date", "ok"],
    ["Initial 30-day waiting period completed", "ok"],
    ["Acute appendicitis is not a permanent exclusion", "ok"],
    ["Discharge summary is blurry (sharpness 0.5)", "warn"],
    ["Final bill with breakup is missing", "warn"],
  ];
  return (
    <div className="rounded-2xl border border-line bg-surface p-5 shadow-[var(--shadow-pop)]" aria-label="Sample claim readiness report">
      <div className="flex items-center justify-between">
        <div>
          <div className="text-[12px] font-medium text-ink-3">Claim readiness · sample</div>
          <div className="text-[15px] font-semibold">Appendicitis · Charminar Hospital</div>
        </div>
        <span className="rounded-full bg-warn-soft px-2.5 py-0.5 text-[12px] font-semibold text-warn">Action required</span>
      </div>
      <div className="mt-5 flex items-center gap-5">
        <div className="relative h-24 w-24 shrink-0">
          <svg viewBox="0 0 120 120" className="h-full w-full -rotate-90" aria-hidden="true">
            <circle cx="60" cy="60" r="52" fill="none" stroke="#f2f4f7" strokeWidth="12" />
            <circle cx="60" cy="60" r="52" fill="none" stroke="#dc6803" strokeWidth="12" strokeLinecap="round" strokeDasharray="326.7" strokeDashoffset={326.7 * (1 - 55 / 95)} />
          </svg>
          <div className="absolute inset-0 grid place-items-center text-[26px] font-bold tabular">55</div>
        </div>
        <div className="grid flex-1 grid-cols-2 gap-3 text-[13px]">
          <div><div className="text-ink-3">Insurer pays</div><div className="text-[18px] font-bold text-ok tabular">₹91,125</div></div>
          <div><div className="text-ink-3">You pay</div><div className="text-[18px] font-bold text-bad tabular">₹58,875</div></div>
        </div>
      </div>
      <ul className="mt-5 space-y-2 border-t border-line pt-4 text-[13px]">
        {rules.map(([t, s]) => (
          <li key={t} className="flex items-center gap-2">
            <span className={`h-2 w-2 rounded-full ${s === "ok" ? "bg-ok" : "bg-warn"}`} aria-hidden />
            <span className={s === "warn" ? "font-medium" : "text-ink-2"}>{t}</span>
          </li>
        ))}
      </ul>
      <div className="mt-4 rounded-lg bg-[#fffaeb] px-3 py-2 text-[12px] text-[#93370d]">A ₹5,000/day room would have saved you ₹39,375 after co-pay.</div>
    </div>
  );
}

export default function Landing() {
  const { user } = useAuth();
  return (
    <div className="min-h-svh bg-surface">
      <PublicHeader
        right={
          user ? (
            <ButtonLink to={homeFor(user.role)} size="sm">Go to dashboard</ButtonLink>
          ) : (
            <>
              <Link to="/plans" className="hidden rounded-lg px-3 py-2 text-ink-2 hover:text-ink sm:block">Plans</Link>
              <Link to="/login" className="rounded-lg px-3 py-2 text-ink-2 hover:text-ink">Sign in</Link>
              <ButtonLink to="/register" size="sm">Get covered</ButtonLink>
            </>
          )
        }
      />

      <section className="mx-auto grid max-w-6xl items-center gap-12 px-4 py-14 sm:px-6 lg:grid-cols-[1.1fr_1fr] lg:py-24">
        <div>
          <span className="inline-flex items-center gap-2 rounded-full bg-brand-soft px-3 py-1 text-[13px] font-semibold text-brand">
            <BadgeCheck className="h-4 w-4" aria-hidden /> Claim readiness, before you submit
          </span>
          <h1 className="mt-5 max-w-[16ch] text-[clamp(2.3rem,5vw,3.6rem)] font-bold leading-[1.05] tracking-[-0.035em]">
            Know what your claim will pay before you file it.
          </h1>
          <p className="mt-5 max-w-[52ch] text-[17px] leading-relaxed text-ink-2">
            InsureSure checks every hospital claim against your policy's rules, reads your scanned documents for blur, and tells you the payout line by
            line, so nothing is rejected for a reason you could have fixed.
          </p>
          <div className="mt-8 flex flex-wrap gap-3">
            <ButtonLink to="/plans" icon={<ShieldCheck className="h-4 w-4" />}>Compare plans</ButtonLink>
            <ButtonLink to="/register" variant="secondary">Create an account <ArrowRight className="h-4 w-4" /></ButtonLink>
          </div>
        </div>
        <SampleReport />
      </section>

      <section className="border-t border-line bg-bg">
        <div className="mx-auto grid max-w-6xl gap-8 px-4 py-14 sm:px-6 md:grid-cols-3">
          {[
            { icon: FileSearch, title: "Every rule, checked", text: "Waiting periods, pre-existing conditions, exclusions, sub-limits, room-rent caps, co-pay and deductibles, applied exactly as your plan defines them." },
            { icon: ScanLine, title: "Documents read for you", text: "Uploaded bills and summaries are checked for blur, darkness and resolution with computer vision, so a bad scan is caught before an officer sees it." },
            { icon: Stethoscope, title: "A payout you can trust", text: "A line-by-line estimate of what the insurer pays and what you pay, with a tip when a different room choice would have saved you money." },
          ].map(({ icon: Icon, title, text }) => (
            <div key={title}>
              <div className="grid h-10 w-10 place-items-center rounded-lg bg-brand text-white"><Icon className="h-5 w-5" aria-hidden /></div>
              <h2 className="mt-4 text-[17px] font-semibold">{title}</h2>
              <p className="mt-2 text-[15px] leading-relaxed text-ink-2">{text}</p>
            </div>
          ))}
        </div>
      </section>

      <section className="mx-auto max-w-6xl px-4 py-14 sm:px-6">
        <h2 className="text-[24px] font-bold tracking-[-0.02em]">One platform, three roles</h2>
        <div className="mt-6 grid gap-4 md:grid-cols-3">
          {[
            { icon: ShieldCheck, role: "Customers", text: "Buy and renew policies, raise claims, upload documents and get a readiness score before submitting." },
            { icon: UserCheck, role: "Verification officers", text: "Work a prioritised queue, review the readiness report and documents, and approve or reject with remarks." },
            { icon: FileSearch, role: "Administrators", text: "Change any plan, rate, disease rule, exclusion or scoring setting, with every change recorded in an audit log." },
          ].map(({ icon: Icon, role, text }) => (
            <div key={role} className="rounded-xl border border-line p-5">
              <Icon className="h-5 w-5 text-brand" aria-hidden />
              <h3 className="mt-3 font-semibold">{role}</h3>
              <p className="mt-1.5 text-[14px] leading-relaxed text-ink-2">{text}</p>
            </div>
          ))}
        </div>
      </section>

      <footer className="border-t border-line">
        <div className="mx-auto flex max-w-6xl flex-wrap justify-between gap-3 px-4 py-6 text-[13px] text-ink-3 sm:px-6">
          <span>InsureSure · a portfolio project. All data is synthetic.</span>
          <span>Preliminary assessment only. Final claim decisions rest with the insurer.</span>
        </div>
      </footer>
    </div>
  );
}
