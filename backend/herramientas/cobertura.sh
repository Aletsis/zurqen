#!/usr/bin/env bash
# Corre las pruebas del backend, une la cobertura de todos los proyectos de pruebas y falla si queda por
# debajo del mínimo (RNF-MAN-02): 80 % de líneas y 80 % de ramas del código escrito a mano.
#
#   herramientas/cobertura.sh                # dotnet test + reporte + umbral
#   herramientas/cobertura.sh --no-build     # los argumentos extra van a dotnet test
#
# Reporte en backend/TestResults/cobertura/ (index.html y resumen.md).
set -euo pipefail
cd "$(dirname "$0")/.."

MINIMO_LINEAS=${ZURQEN_COBERTURA_LINEAS:-80}
MINIMO_RAMAS=${ZURQEN_COBERTURA_RAMAS:-80}
SALIDA=TestResults/cobertura

rm -rf TestResults
dotnet test "$@" --results-directory TestResults/crudo
dotnet reportgenerator \
    -reports:"TestResults/crudo/**/coverage.cobertura.xml" \
    -targetdir:"$SALIDA" \
    -reporttypes:"Html;Cobertura;MarkdownSummaryGithub;TextSummary" \
    -title:"ZURQEN backend" >/dev/null
mv "$SALIDA/SummaryGithub.md" "$SALIDA/resumen.md"
cat "$SALIDA/Summary.txt"

python3 - "$SALIDA/Cobertura.xml" "$MINIMO_LINEAS" "$MINIMO_RAMAS" <<'PY'
import sys
import xml.etree.ElementTree as ET

raiz = ET.parse(sys.argv[1]).getroot()
lineas = float(raiz.get("line-rate")) * 100
ramas = float(raiz.get("branch-rate")) * 100
min_lineas, min_ramas = float(sys.argv[2]), float(sys.argv[3])
print(f"\nCobertura: {lineas:.1f} % de líneas (mínimo {min_lineas:.0f} %), {ramas:.1f} % de ramas (mínimo {min_ramas:.0f} %).", flush=True)
fallas = []
if lineas < min_lineas:
    fallas.append("líneas")
if ramas < min_ramas:
    fallas.append("ramas")
if fallas:
    print(f"error: la cobertura de {' y '.join(fallas)} está por debajo del mínimo (RNF-MAN-02).", file=sys.stderr)
    sys.exit(1)
PY
