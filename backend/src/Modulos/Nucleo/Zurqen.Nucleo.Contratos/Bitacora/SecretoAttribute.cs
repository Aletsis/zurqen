namespace Zurqen.Nucleo.Contratos.Bitacora;

/// <summary>
/// La propiedad nunca llega a la bitácora (S1, D7): contraseñas, llaves, claves del segundo factor, certificados.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = true)]
public sealed class SecretoAttribute : Attribute;
