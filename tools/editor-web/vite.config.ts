import { defineConfig } from "vitest/config";
import preact from "@preact/preset-vite";

// base "./" lets the built editor run from any folder or static host.
export default defineConfig({
  base: "./",
  plugins: [preact()],
  build: { target: "es2022", chunkSizeWarningLimit: 1200 },
  test: { environment: "node", include: ["tests/**/*.test.ts"] },
});
