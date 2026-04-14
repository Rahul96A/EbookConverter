import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

// Vite dev server on :5173, proxying /api calls to the embedded Kestrel server on :5123.
// This avoids CORS issues during development while keeping the React and .NET
// codebases completely separate.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      "/api": {
        target: "http://localhost:5123",
        changeOrigin: true,
      },
    },
  },
});
