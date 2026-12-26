import tailwindcss from "@tailwindcss/vite";
import react from "@vitejs/plugin-react";
import { defineConfig } from "vite";

export default defineConfig({
  plugins: [react(), tailwindcss()],
  // The production build is served by the ASP.NET Core API.
  build: { outDir: "../src/InsureSure.Api/wwwroot", emptyOutDir: true },
  server: { proxy: { "/api": "http://localhost:5080" } },
});
