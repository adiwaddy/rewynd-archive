import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// Relative base lets the same build run at a domain root, a GitHub Pages
// sub-path, or inside the desktop launcher's local vault.
export default defineConfig({
  base: './',
  plugins: [react()],
  build: {
    target: 'es2020',
    chunkSizeWarningLimit: 1600,
    sourcemap: false,
  },
});
