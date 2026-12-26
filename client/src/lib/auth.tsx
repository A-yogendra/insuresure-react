import { useQueryClient } from "@tanstack/react-query";
import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from "react";
import { api, setUnauthorizedHandler, tokenStore } from "./api";
import type { AuthResponse, User } from "./types";

type Ctx = {
  user: User | null;
  loading: boolean;
  signIn: (res: AuthResponse) => void;
  signOut: () => void;
};

const AuthContext = createContext<Ctx | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const qc = useQueryClient();
  const [user, setUser] = useState<User | null>(null);
  const [loading, setLoading] = useState(() => Boolean(tokenStore.get()));

  const signOut = useCallback(() => {
    tokenStore.set(null);
    setUser(null);
    qc.clear();
  }, [qc]);

  useEffect(() => {
    setUnauthorizedHandler(signOut);
    if (!tokenStore.get()) return;
    api.get<User>("/auth/me").then(setUser).catch(signOut).finally(() => setLoading(false));
  }, [signOut]);

  const signIn = useCallback((res: AuthResponse) => {
    tokenStore.set(res.token);
    qc.clear();
    setUser(res.user);
  }, [qc]);

  return <AuthContext.Provider value={{ user, loading, signIn, signOut }}>{children}</AuthContext.Provider>;
}

// eslint-disable-next-line react-refresh/only-export-components
export function useAuth() {
  const c = useContext(AuthContext);
  if (!c) throw new Error("useAuth must be used inside AuthProvider");
  return c;
}

export const homeFor = (role: string | undefined) => (role === "Admin" ? "/admin" : role === "Officer" ? "/officer" : "/app");
