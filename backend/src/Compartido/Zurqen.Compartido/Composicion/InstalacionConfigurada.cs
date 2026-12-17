using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Composicion;

/// <summary>
/// El modo de instalación que dice la configuración de este proceso (<see cref="SeguridadDelHost.ClaveModoDeInstalacion"/>);
/// los hosts lo registran como singleton al arrancar.
/// </summary>
public sealed record InstalacionConfigurada(ModoDeInstalacion Modo);
