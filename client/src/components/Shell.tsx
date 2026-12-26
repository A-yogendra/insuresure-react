import { ClipboardList, FileText, Gauge, Inbox, LayoutDashboard, LogOut, Menu, ScrollText, Shield, Table2, X } from "lucide-react";
import { useState, type ReactNode } from "react";
import { Link, NavLink, Outlet, useLocation } from "react-router-dom";
import { useAuth } from "../lib/auth";

const nav = {
  Customer: [
    { to: "/app", label: "Overview", icon: LayoutDashboard, end: true },
    { to: "/app/policies", label: "My policies", icon: Shield },
    { to: "/app/claims", label: "My claims", icon: ClipboardList },
    { to: "/plans", label: "Browse plans", icon: FileText },
  ],
  Officer: [
    { to: "/officer", label: "Overview", icon: Gauge, end: true },
    { to: "/officer/queue", label: "Claim queue", icon: Inbox },
  ],
  Admin: [
    { to: "/admin", label: "Overview", icon: Gauge, end: true },
    { to: "/admin/tables", label: "Rules & reference data", icon: Table2 },
    { to: "/admin/audit", label: "Audit log", icon: ScrollText },
  ],
};

export function Logo({ light = false }: { light?: boolean }) {
  return (
    <span className={`flex items-center gap-2 text-[17px] font-bold tracking-[-0.02em] ${light ? "text-white" : "text-ink"}`}>
      <svg viewBox="0 0 64 64" className="h-7 w-7" aria-hidden="true">
        <rect width="64" height="64" rx="14" fill={light ? "#ffffff" : "#0e6b57"} />
        <path d="M32 12 16 18v12c0 10.5 6.8 19.3 16 22 9.2-2.7 16-11.5 16-22V18z" fill={light ? "#0e6b57" : "#fff"} />
        <path d="m25 32 5 5 10-11" fill="none" stroke={light ? "#fff" : "#0e6b57"} strokeWidth="4" strokeLinecap="round" strokeLinejoin="round" />
      </svg>
      InsureSure
    </span>
  );
}

export default function Shell() {
  const { user, signOut } = useAuth();
  const [open, setOpen] = useState(false);
  const location = useLocation();
  const items = user ? nav[user.role] : [];
  const roleLabel = user?.role === "Officer" ? "Verification officer" : user?.role === "Admin" ? "Administrator" : "Customer";

  const sidebar = (
    <div className="flex h-full flex-col">
      <div className="px-5 py-5">
        <Link to="/" onClick={() => setOpen(false)}>
          <Logo />
        </Link>
      </div>
      <nav className="flex-1 space-y-0.5 px-3" aria-label="Main">
        {items.map(({ to, label, icon: Icon, ...rest }) => (
          <NavLink
            key={to}
            to={to}
            end={"end" in rest ? rest.end : false}
            onClick={() => setOpen(false)}
            className={({ isActive }) =>
              `flex items-center gap-3 rounded-lg px-3 py-2 text-[14px] font-semibold transition-colors ${isActive ? "bg-brand-soft text-brand" : "text-ink-2 hover:bg-bg hover:text-ink"}`
            }
          >
            <Icon className="h-[18px] w-[18px]" aria-hidden />
            {label}
          </NavLink>
        ))}
      </nav>
      <div className="border-t border-line p-4">
        <div className="flex items-center gap-3">
          <span className="grid h-9 w-9 shrink-0 place-items-center rounded-full bg-brand text-[14px] font-bold text-white">{user?.name.slice(0, 1).toUpperCase()}</span>
          <div className="min-w-0 flex-1">
            <div className="truncate text-[14px] font-semibold">{user?.name}</div>
            <div className="truncate text-[12px] text-ink-3">{roleLabel}</div>
          </div>
          <button onClick={signOut} className="rounded-md p-2 text-ink-3 hover:bg-bg hover:text-ink" aria-label="Sign out" title="Sign out">
            <LogOut className="h-4 w-4" />
          </button>
        </div>
      </div>
    </div>
  );

  return (
    <div className="min-h-svh lg:grid lg:grid-cols-[256px_1fr]">
      <aside className="sticky top-0 hidden h-svh border-r border-line bg-surface lg:block">{sidebar}</aside>

      <header className="sticky top-0 z-30 flex items-center justify-between border-b border-line bg-surface/95 px-4 py-3 backdrop-blur lg:hidden">
        <Logo />
        <button onClick={() => setOpen(true)} className="rounded-md p-2 text-ink-2 hover:bg-bg" aria-label="Open menu">
          <Menu className="h-5 w-5" />
        </button>
      </header>
      {open ? (
        <div className="fixed inset-0 z-40 lg:hidden">
          <div className="absolute inset-0 bg-[#0f1729]/40" onClick={() => setOpen(false)} />
          <div className="absolute inset-y-0 left-0 w-72 bg-surface shadow-[var(--shadow-pop)]">
            <button onClick={() => setOpen(false)} className="absolute right-3 top-4 rounded-md p-2 text-ink-3 hover:bg-bg" aria-label="Close menu">
              <X className="h-5 w-5" />
            </button>
            {sidebar}
          </div>
        </div>
      ) : null}

      <main key={location.pathname.split("/").slice(0, 3).join("/")} className="min-w-0 px-4 py-6 sm:px-6 lg:px-10 lg:py-8">
        <div className="mx-auto max-w-6xl">
          <Outlet />
        </div>
      </main>
    </div>
  );
}

export function PublicHeader({ right }: { right?: ReactNode }) {
  return (
    <header className="border-b border-line bg-surface">
      <div className="mx-auto flex max-w-6xl items-center justify-between gap-4 px-4 py-4 sm:px-6">
        <Link to="/">
          <Logo />
        </Link>
        <nav className="flex items-center gap-2 text-[14px] font-semibold">{right}</nav>
      </div>
    </header>
  );
}
