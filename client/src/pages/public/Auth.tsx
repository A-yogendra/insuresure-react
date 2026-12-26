import { useMutation } from "@tanstack/react-query";
import { useState, type FormEvent } from "react";
import { Link, Navigate, useNavigate, useSearchParams } from "react-router-dom";
import { Logo } from "../../components/Shell";
import { Button, ErrorAlert, SelectInput, TextInput } from "../../components/ui";
import { api } from "../../lib/api";
import { homeFor, useAuth } from "../../lib/auth";
import type { AuthResponse, Gender } from "../../lib/types";

function AuthLayout({ title, subtitle, children }: { title: string; subtitle: string; children: React.ReactNode }) {
  return (
    <div className="grid min-h-svh lg:grid-cols-2">
      <aside className="hidden flex-col justify-between bg-brand p-12 text-white lg:flex">
        <Link to="/"><Logo light /></Link>
        <div>
          <p className="max-w-[20ch] text-[32px] font-bold leading-tight tracking-[-0.03em]">Claims checked against every rule before they reach the insurer.</p>
          <p className="mt-4 max-w-[46ch] text-[15px] leading-relaxed text-white/80">Eligibility, waiting periods, exclusions, document quality and a line-by-line payout estimate, in one report.</p>
        </div>
        <p className="text-[13px] text-white/70">All data in this demo is synthetic.</p>
      </aside>
      <main className="flex items-center justify-center px-4 py-10 sm:px-6">
        <div className="w-full max-w-md">
          <Link to="/" className="mb-8 inline-block lg:hidden"><Logo /></Link>
          <h1 className="text-[26px] font-bold tracking-[-0.02em]">{title}</h1>
          <p className="mt-1 text-[15px] text-ink-2">{subtitle}</p>
          <div className="mt-8">{children}</div>
        </div>
      </main>
    </div>
  );
}

export function Login() {
  const { user, signIn } = useAuth();
  const nav = useNavigate();
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const m = useMutation({
    mutationFn: () => api.send<AuthResponse>("POST", "/auth/login", { email, password }),
    onSuccess: (res) => { signIn(res); nav(homeFor(res.user.role)); },
  });
  if (user) return <Navigate to={homeFor(user.role)} replace />;
  return (
    <AuthLayout title="Sign in" subtitle="Customers, verification officers and administrators all sign in here.">
      <form onSubmit={(e: FormEvent) => { e.preventDefault(); m.mutate(); }} className="space-y-4">
        <ErrorAlert error={m.error} />
        <TextInput label="Email" type="email" autoComplete="username" value={email} onChange={(e) => setEmail(e.target.value)} required />
        <TextInput label="Password" type="password" autoComplete="current-password" value={password} onChange={(e) => setPassword(e.target.value)} required />
        <Button type="submit" loading={m.isPending} className="w-full">Sign in</Button>
      </form>
      <p className="mt-6 text-center text-[14px] text-ink-2">New to InsureSure? <Link to="/register" className="font-semibold text-brand hover:underline">Create an account</Link></p>
    </AuthLayout>
  );
}

export function Register() {
  const { user, signIn } = useAuth();
  const nav = useNavigate();
  const [params] = useSearchParams();
  const [f, setF] = useState({ fullName: "", email: "", password: "", dateOfBirth: "", gender: "Female" as Gender, phone: "", city: "" });
  const set = (k: keyof typeof f) => (e: { target: { value: string } }) => setF({ ...f, [k]: e.target.value });
  const m = useMutation({
    mutationFn: () => api.send<AuthResponse>("POST", "/auth/register", { ...f, phone: f.phone || null, city: f.city || null, addressLine: null }),
    onSuccess: (res) => { signIn(res); nav(params.get("plan") ? `/app/buy/${params.get("plan")}` : "/app"); },
  });
  if (user) return <Navigate to={homeFor(user.role)} replace />;
  return (
    <AuthLayout title="Create your account" subtitle="You'll be able to buy a policy straight away.">
      <form onSubmit={(e: FormEvent) => { e.preventDefault(); m.mutate(); }} className="space-y-4">
        <ErrorAlert error={m.error} />
        <TextInput label="Full name" autoComplete="name" value={f.fullName} onChange={set("fullName")} required />
        <TextInput label="Email" type="email" autoComplete="email" value={f.email} onChange={set("email")} required />
        <TextInput label="Password" type="password" autoComplete="new-password" value={f.password} onChange={set("password")} required minLength={8} hint="At least 8 characters with upper and lower case, a digit and a symbol." />
        <div className="grid grid-cols-2 gap-4">
          <TextInput label="Date of birth" type="date" value={f.dateOfBirth} onChange={set("dateOfBirth")} required />
          <SelectInput label="Gender" value={f.gender} onChange={set("gender")}>
            <option>Female</option><option>Male</option><option>Other</option>
          </SelectInput>
        </div>
        <div className="grid grid-cols-2 gap-4">
          <TextInput label="Phone (optional)" type="tel" autoComplete="tel" value={f.phone} onChange={set("phone")} />
          <TextInput label="City (optional)" autoComplete="address-level2" value={f.city} onChange={set("city")} />
        </div>
        <Button type="submit" loading={m.isPending} className="w-full">Create account</Button>
      </form>
      <p className="mt-6 text-center text-[14px] text-ink-2">Already have an account? <Link to="/login" className="font-semibold text-brand hover:underline">Sign in</Link></p>
    </AuthLayout>
  );
}
