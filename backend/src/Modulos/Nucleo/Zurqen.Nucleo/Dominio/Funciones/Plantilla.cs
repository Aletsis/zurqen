namespace Zurqen.Nucleo.Dominio.Funciones;

/// <summary>
/// De dónde toma una función sus valores predeterminados (RF-NUC-03, S1 D4 y D5). Cada empresa nace con una función
/// por plantilla; la de Dirección es de sistema: no se borra, conserva los candados y exige segundo factor.
/// </summary>
public enum Plantilla
{
    Ventas,
    Administracion,
    Direccion,
}
