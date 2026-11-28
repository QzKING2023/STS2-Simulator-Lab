import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';

// THROWAWAY UI PROTOTYPE (Wayfinder #68)
export default defineConfig({
  plugins: [react(), tailwindcss()],
});
