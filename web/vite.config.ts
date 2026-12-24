import { svelte } from '@sveltejs/vite-plugin-svelte';
import { defineConfig } from 'vitest/config';

export default defineConfig({
  plugins: [svelte()],
  // iPad Air 1 stops at iOS 12.5, so both JS and CSS are lowered to Safari 12.
  build: { target: 'safari12', cssTarget: 'safari12' },
  server: { proxy: { '/api': 'http://localhost:8787', '/ws': { target: 'ws://localhost:8787', ws: true } } },
  test: { include: ['src/**/*.test.ts'] }
});
