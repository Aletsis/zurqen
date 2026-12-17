#!/usr/bin/env bash
# Pruebas de mutación del backend (RNF-MAN-02): falla si las pruebas matan menos del 80 % de los mutantes.
#
#   herramientas/mutaciones.sh                 # solo lo que cambió respecto de origin/main
#   herramientas/mutaciones.sh feat/otra-rama  # respecto de otra base (la rama padre de un PR apilado)
#   herramientas/mutaciones.sh --todo          # todo el código (CI lo corre cada semana y a mano)
#
# Con una base se mutan los archivos de src/ que cambiaron desde que la rama salió de ella (incluidos los que no
# están en un commit) y los que prueba cada *Tests.cs que cambió; lo demás ya pasó en su PR. El umbral se mide
# sobre esos mutantes. Los argumentos que siguen a la base van a dotnet stryker. Reporte en
# backend/StrykerOutput/reports/.
#
# No se usa --since de Stryker.NET: en un worktree de git arma mal las rutas y no muta nada.
set -euo pipefail
cd "$(dirname "$0")/.."

base=${1:-origin/main}
shift || true
if [[ "$base" == "--todo" ]]; then
    echo "Mutando todo el backend."
    exec dotnet stryker --output StrykerOutput "$@"
fi

if ! desde=$(git merge-base "$base" HEAD 2>/dev/null); then
    echo "No existe la base '$base'. Usa una rama o un commit (git fetch si es remota), o --todo." >&2
    exit 2
fi

# Lo mismo que excluye stryker-config.json: código generado o de arranque.
excluido() {
    [[ "$1" == */Migraciones/* || "$1" == *DbContextFactory.cs || "$1" == */Infraestructura/Datos/Configuraciones/* ||
        "$1" == */Program.cs ]]
}

archivos=()
agregar() {
    local a=$1 ya
    [[ -f "$a" ]] && ! excluido "$a" || return 0
    for ya in "${archivos[@]+"${archivos[@]}"}"; do [[ "$ya" == "$a" ]] && return 0; done
    archivos+=("$a")
}

while IFS= read -r cambio; do
    if [[ "$cambio" == tests/*Tests.cs ]]; then
        # La prueba de X está en XTests.cs: si cambió, se vuelve a mutar X.
        nombre=$(basename "$cambio" Tests.cs)
        while IFS= read -r probado; do agregar "$probado"; done < <(git ls-files -- "src/*/$nombre.cs")
    elif [[ "$cambio" == src/*.cs ]]; then
        agregar "$cambio"
    fi
done < <(
    git diff --name-only --relative --diff-filter=d "$desde" -- 'src/*.cs' 'tests/*.cs'
    git ls-files --others --exclude-standard -- 'src/*.cs' 'tests/*.cs'
)

if [[ ${#archivos[@]} -eq 0 ]]; then
    echo "Nada que mutar: ningún archivo de src/ cambió respecto de $base."
    exit 0
fi

echo "Mutando ${#archivos[@]} archivo(s) que cambiaron respecto de $base:"
patrones=()
for a in "${archivos[@]}"; do
    echo "  $a"
    patrones+=(--mutate "**/$a")
done
exec dotnet stryker --output StrykerOutput "${patrones[@]}" "$@"
