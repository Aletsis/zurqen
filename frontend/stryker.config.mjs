// Pruebas de mutación del frontend (RNF-MAN-02): `pnpm test:mutaciones`. Falla por debajo de 80 %.
/** @type {import('@stryker-mutator/api/core').PartialStrykerOptions} */
export default {
  testRunner: 'vitest',
  // Con pnpm, Stryker no descubre los plugins solo.
  plugins: ['@stryker-mutator/vitest-runner'],
  mutate: [
    'src/**/*.{ts,tsx}',
    '!src/**/*.test.{ts,tsx}',
    '!src/pruebas/**',
    '!src/compartido/api/esquema.ts', // generado desde OpenAPI
    '!src/main.tsx', // arranque: solo monta <App />
  ],
  reporters: ['progress', 'clear-text', 'html', 'json'],
  htmlReporter: { fileName: 'reports/mutaciones/index.html' },
  jsonReporter: { fileName: 'reports/mutaciones/mutation-report.json' },
  thresholds: { high: 90, low: 80, break: 80 },
  tempDirName: '.stryker-tmp',
  // Stryker reescribe el tsconfig con la API de JavaScript de TypeScript, que TypeScript 7 ya no trae.
  // Nuestro tsconfig no apunta fuera del proyecto, así que no hace falta: se le da un archivo que no existe.
  tsconfigFile: 'tsconfig.no-se-reescribe.json',
}
