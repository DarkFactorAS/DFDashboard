import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
import tailwindcss from "@tailwindcss/vite";

// Dev server port and API target can be overridden:
// DFDASHBOARD_DEV_PORT (default 8291) and DFDASHBOARD_API_URL (default http://localhost:8292).
const devPort = Number(process.env.DFDASHBOARD_DEV_PORT) || 8291;
const apiUrl = process.env.DFDASHBOARD_API_URL || "http://localhost:8292";

export default defineConfig({
  plugins: [react(), tailwindcss()],
  test: {
    environment: "jsdom",
    include: ["js/**/*.test.{js,jsx}"],
    coverage: {
      provider: "v8",
      reporter: ["text", "json-summary"],
      reportsDirectory: "coverage",
      include: ["js/**/*.{js,jsx}"],
      exclude: ["js/**/*.test.*", "js/main.jsx"],
    },
  },
  build: { outDir: "dist", emptyOutDir: true },
  server: { port: devPort, strictPort: true, proxy: { "/api": apiUrl } },
});
