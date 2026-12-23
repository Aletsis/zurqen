#!/usr/bin/env bash
# Migraciones de todos los módulos, cada uno con su DbContext, su esquema y su historial (<esquema>.__ef_migraciones).
#
#   herramientas/migraciones.sh aplicar     # dotnet ef database update por módulo
#   herramientas/migraciones.sh verificar   # falla si un modelo tiene cambios sin migración
#
# Los argumentos extra se pasan a dotnet ef (por ejemplo --no-build). La cadena de conexión sale de
# ZURQEN_MIGRACIONES_CS (rol zurqen_owner); sin ella se usa la base local zurqen.
set -euo pipefail
cd "$(dirname "$0")/.."

# En orden de dependencia: el Núcleo crea app_empresa_actual(), que usan las políticas RLS de los demás.
MODULOS=(Nucleo Fiscal Comercial Facturacion)

# Un módulo nuevo que no esté en la lista se quedaría sin migrar en CI: mejor fallar aquí.
for carpeta in src/Modulos/*/; do
    nombre=$(basename "$carpeta")
    if [[ ! " ${MODULOS[*]} " == *" $nombre "* ]]; then
        echo "error: el módulo $nombre no está en MODULOS de herramientas/migraciones.sh" >&2
        exit 1
    fi
done

accion=${1:-}
shift || true
for modulo in "${MODULOS[@]}"; do
    proyecto="src/Modulos/$modulo/Zurqen.$modulo"
    echo "── $modulo"
    case $accion in
        aplicar) dotnet ef database update --project "$proyecto" "$@" ;;
        verificar) dotnet ef migrations has-pending-model-changes --project "$proyecto" "$@" ;;
        *) echo "uso: $0 aplicar|verificar [argumentos de dotnet ef]" >&2; exit 2 ;;
    esac
done
