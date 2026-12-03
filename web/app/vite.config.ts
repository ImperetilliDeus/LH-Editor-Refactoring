import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// The .NET runtime is copied to public/lhcore by `npm run build:core` and loaded at run time, not bundled.
export default defineConfig({
  plugins: [react()],
  base: './',
  // three.js (the 3D view, about 520 kB) is its own chunk, loaded only when the view first opens.
  build: { chunkSizeWarningLimit: 600 },
});
