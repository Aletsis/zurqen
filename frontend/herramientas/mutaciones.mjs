// Pruebas de mutación del frontend (RNF-MAN-02): falla si las pruebas matan menos del 80 % de los mutantes.
//
//   pnpm test:mutaciones                       solo lo que cambió respecto de origin/main
//   pnpm test:mutaciones -- feat/otra-rama     respecto de otra base (la rama padre de un PR apilado)
//   pnpm test:mutaciones -- --todo             todo el código (CI lo corre cada semana y a mano)
//
// Con una base se mutan los archivos de src/ que cambiaron desde que la rama salió de ella (incluidos los que no
// están en un commit) y los que prueba cada *.test.ts(x) que cambió; lo demás ya pasó en su PR. El umbral se mide
// sobre esos mutantes. Las exclusiones de stryker.config.mjs se respetan aquí.
import { execFileSync, spawnSync } from 'node:child_process'
import { existsSync } from 'node:fs'

const argumento = process.argv.slice(2).find((a) => a !== '--')
const stryker = (extra) => {
  const r = spawnSync('pnpm', ['exec', 'stryker', 'run', ...extra], { stdio: 'inherit' })
  process.exit(r.status ?? 1)
}

if (argumento === '--todo') {
  console.log('Mutando todo el frontend.')
  stryker([])
}

const base = argumento ?? 'origin/main'
const git = (...a) => execFileSync('git', a, { encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'] }).split('\n').filter(Boolean)

let desde
try {
  ;[desde] = git('merge-base', base, 'HEAD')
} catch {
  console.error(`No existe la base '${base}'. Usa una rama o un commit (git fetch si es remota), o --todo.`)
  process.exit(2)
}

const cambiados = [
  ...git('diff', '--name-only', '--relative', '--diff-filter=d', desde, '--', 'src'),
  ...git('ls-files', '--others', '--exclude-standard', '--', 'src'),
]

const PRUEBA = /\.test\.(ts|tsx)$/
const excluido = (a) =>
  a.startsWith('src/pruebas/') || a === 'src/compartido/api/esquema.ts' || a === 'src/main.tsx'

const aMutar = new Set()
for (const archivo of cambiados) {
  const candidatos = PRUEBA.test(archivo)
    ? ['.ts', '.tsx'].map((ext) => archivo.replace(PRUEBA, ext))
    : [archivo]
  for (const c of candidatos) {
    if (/\.(ts|tsx)$/.test(c) && !PRUEBA.test(c) && !excluido(c) && existsSync(c)) aMutar.add(c)
  }
}

if (aMutar.size === 0) {
  console.log(`Nada que mutar: ningún archivo de src/ cambió respecto de ${base}.`)
  process.exit(0)
}

console.log(`Mutando ${aMutar.size} archivo(s) que cambiaron respecto de ${base}:`)
for (const a of aMutar) console.log(`  ${a}`)
stryker(['--mutate', [...aMutar].join(',')])
