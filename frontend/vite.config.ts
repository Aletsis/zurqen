import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

// En Android/iOS, `tauri dev` define TAURI_DEV_HOST con la IP de la máquina
// para que el dispositivo pueda alcanzar el servidor de Vite.
const host = process.env.TAURI_DEV_HOST

export default defineConfig({
  plugins: [react()],
  clearScreen: false,
  envPrefix: ['VITE_', 'TAURI_ENV_'],
  server: {
    port: 5173,
    strictPort: true,
    host: host || false,
    hmr: host ? { protocol: 'ws', host, port: 5174 } : undefined,
    watch: { ignored: ['**/src-tauri/**'] },
  },
  build: {
    target: process.env.TAURI_ENV_PLATFORM === 'windows' ? 'chrome105' : 'safari15',
    sourcemap: !!process.env.TAURI_ENV_DEBUG,
  },
  // Pruebas y cobertura mínima (RNF-MAN-02): 80 % de líneas, ramas, funciones y sentencias.
  test: {
    environment: 'jsdom',
    setupFiles: ['src/pruebas/configuracion.ts'],
    include: ['src/**/*.test.{ts,tsx}'],
    restoreMocks: true,
    unstubEnvs: true,
    coverage: {
      provider: 'v8',
      include: ['src/**/*.{ts,tsx}'],
      exclude: [
        'src/**/*.test.{ts,tsx}',
        'src/pruebas/**',
        // Generado desde el OpenAPI del backend.
        'src/compartido/api/esquema.ts',
        // Arranque: solo monta <App /> en el DOM; App se prueba por separado.
        'src/main.tsx',
      ],
      reporter: ['text', 'html', 'json-summary', 'lcov'],
      reportsDirectory: 'coverage',
      thresholds: { lines: 80, branches: 80, functions: 80, statements: 80 },
    },
  },
})
