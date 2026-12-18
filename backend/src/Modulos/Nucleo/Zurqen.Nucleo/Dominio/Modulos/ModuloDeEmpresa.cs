using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Dominio.Modulos;

/// <summary>
/// Un módulo que no es base y que la empresa activó alguna vez (RF-NUC-13). Sin fila, el módulo está inactivo: las
/// empresas nacen solo con los módulos base. Desactivar solo lo marca; nunca borra la fila ni los datos del módulo.
/// </summary>
public sealed class ModuloDeEmpresa : EntidadDeEmpresa
{
    /// <summary>Para EF Core.</summary>
    private ModuloDeEmpresa()
    {
        Clave = string.Empty;
    }

    private ModuloDeEmpresa(string clave)
    {
        Clave = clave;
    }

    /// <summary>La del manifiesto del módulo; no se renombra.</summary>
    public string Clave { get; private set; }

    public bool Activo { get; private set; }

    /// <summary>La última vez que se activó.</summary>
    public DateTimeOffset ActivadoEn { get; private set; }

    public Guid? ActivadoPor { get; private set; }

    /// <summary>La última vez que se desactivó, si hoy está inactivo.</summary>
    public DateTimeOffset? DesactivadoEn { get; private set; }

    public Guid? DesactivadoPor { get; private set; }

    public static ModuloDeEmpresa Activar(string clave, DateTimeOffset ahora, Guid? por)
    {
        var modulo = new ModuloDeEmpresa(clave);
        modulo.Reactivar(ahora, por);
        return modulo;
    }

    public void Reactivar(DateTimeOffset ahora, Guid? por)
    {
        Activo = true;
        ActivadoEn = ahora;
        ActivadoPor = por;
        DesactivadoEn = null;
        DesactivadoPor = null;
    }

    public void Desactivar(DateTimeOffset ahora, Guid? por)
    {
        Activo = false;
        DesactivadoEn = ahora;
        DesactivadoPor = por;
    }
}
