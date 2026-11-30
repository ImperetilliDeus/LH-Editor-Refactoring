import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// The .NET runtime is copied to public/lhcore by `npm run build:core` and loaded at run time, not bundled.
export default defineConfig({
  plugins: [react()],
  base: './',
});
