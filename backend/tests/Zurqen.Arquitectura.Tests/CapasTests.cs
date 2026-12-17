using Microsoft.EntityFrameworkCore;
using NetArchTest.Rules;
using Zurqen.Arquitectura.Tests.Soporte;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Arquitectura.Tests;

/// <summary>
/// RNF-MAN-01: capas dentro de cada proyecto (Dominio, Aplicacion, Infraestructura, Endpoints), Compartido sin
/// negocio y hosts que solo componen.
/// </summary>
public sealed class CapasTests
{
    private static readonly string[] Frameworks = ["Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Npgsql"];

    public static TheoryData<string> NoHosts => Nombres(c => c.Tipo != TipoDeComponente.Host);

    public static TheoryData<string> Hosts => Nombres(c => c.Tipo == TipoDeComponente.Host);

    public static TheoryData<string> Contratos => Nombres(c => c.Tipo == TipoDeComponente.Contratos);

    public static TheoryData<string> Implementaciones => Nombres(c => c.Tipo == TipoDeComponente.Implementacion);

    [Theory]
    [MemberData(nameof(NoHosts))]
    public void Dominio_no_depende_de_EF_Core_ni_de_ASP_NET(string nombre) =>
        Cumple(Capa(nombre, "Dominio").ShouldNot().HaveDependencyOnAny(Frameworks));

    [Theory]
    [MemberData(nameof(NoHosts))]
    public void Dominio_no_depende_de_las_otras_capas(string nombre) =>
        Cumple(Capa(nombre, "Dominio").ShouldNot()
            .HaveDependencyOnAny(EspaciosDeCapa("Aplicacion", "Infraestructura", "Endpoints", "Composicion")));

    [Theory]
    [MemberData(nameof(NoHosts))]
    public void Aplicacion_no_depende_de_Infraestructura_ni_de_Endpoints(string nombre) =>
        Cumple(Capa(nombre, "Aplicacion").ShouldNot()
            .HaveDependencyOnAny(EspaciosDeCapa("Infraestructura", "Endpoints")));

    [Theory]
    [MemberData(nameof(Contratos))]
    public void Los_contratos_no_dependen_de_EF_Core_ni_de_ASP_NET(string nombre) =>
        Cumple(Types.InAssembly(Solucion.Ensamblado(Componente(nombre))).ShouldNot().HaveDependencyOnAny(Frameworks));

    [Fact]
    public void Compartido_no_tiene_entidades_de_negocio_tablas_ni_modulos()
    {
        var compartido = Solucion.Ensamblado(Componente(Soporte.Componente.Compartido));

        var deNegocio = compartido.GetTypes()
            .Where(t => !t.IsAbstract && (Es<Entidad>(t) || Es<DbContext>(t) || Es<IModulo>(t)))
            .Select(t => t.FullName);

        Assert.Empty(deNegocio);
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public void Los_hosts_solo_componen_modulos(string nombre)
    {
        var deNegocio = Solucion.Ensamblado(Componente(nombre)).GetTypes()
            .Where(t => Es<Entidad>(t) || Es<DbContext>(t) || Es<IModulo>(t) || EsManejador(t))
            .Select(t => t.FullName);

        Assert.Empty(deNegocio);
    }

    [Theory]
    [MemberData(nameof(Implementaciones))]
    public void Cada_modulo_implementa_IModulo_con_su_clave(string nombre)
    {
        var componente = Componente(nombre);

        var manifiesto = Manifiesto(componente);

        Assert.Equal(componente.Modulo!.ToLowerInvariant(), manifiesto.Clave);
        Assert.False(string.IsNullOrWhiteSpace(manifiesto.Nombre));
        Assert.False(string.IsNullOrWhiteSpace(manifiesto.Descripcion));
    }

    /// <summary>RF-NUC-13: solo Núcleo y Fiscal son base (regla 4), y esos no se pueden desactivar.</summary>
    [Theory]
    [MemberData(nameof(Implementaciones))]
    public void Solo_los_modulos_base_se_declaran_base(string nombre)
    {
        var componente = Componente(nombre);

        Assert.Equal(componente.EsDeModuloBase, Manifiesto(componente).EsBase);
    }

    /// <summary>
    /// RNF-MAN-03 (S2, D9): cada módulo declara sus permisos y los nombres son únicos en la plataforma, porque las
    /// funciones los guardan por nombre.
    /// </summary>
    [Fact]
    public void Los_nombres_de_permiso_son_unicos_entre_todos_los_modulos()
    {
        var nombres = Solucion.Componentes
            .Where(c => c.Tipo == TipoDeComponente.Implementacion)
            .SelectMany(c => Manifiesto(c).Permisos.Select(d => d.Permiso.Nombre))
            .ToList();

        Assert.NotEmpty(nombres);
        Assert.Empty(nombres.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key));
    }

    /// <summary>
    /// RF-NUC-13: si un módulo usa los contratos de otro que no es base, lo declara como dependencia, para que no se
    /// pueda activar sin él. Puede declarar más (por ejemplo, uno del que solo consume eventos).
    /// </summary>
    [Theory]
    [MemberData(nameof(Implementaciones))]
    public void Las_dependencias_del_manifiesto_incluyen_los_contratos_que_usa(string nombre)
    {
        var componente = Componente(nombre);
        var usados = Solucion.Referencias(componente)
            .Select(r => Solucion.Componentes.SingleOrDefault(c => c.Nombre == r))
            .Where(c => c is { Tipo: TipoDeComponente.Contratos, EsDeModuloBase: false } && c.Modulo != componente.Modulo)
            .Select(c => c!.Modulo!.ToLowerInvariant());

        Assert.Empty(usados.Except(Manifiesto(componente).Dependencias));
    }

    private static ManifiestoDeModulo Manifiesto(Componente componente)
    {
        var tipo = Assert.Single(
            Solucion.Ensamblado(componente).GetTypes(), t => !t.IsAbstract && Es<IModulo>(t));
        return ((IModulo)Activator.CreateInstance(tipo)!).Manifiesto;
    }

    private static Componente Componente(string nombre) => Solucion.Componentes.Single(c => c.Nombre == nombre);

    private static PredicateList Capa(string nombre, string capa) =>
        Types.InAssembly(Solucion.Ensamblado(Componente(nombre))).That().ResideInNamespace($"{nombre}.{capa}");

    /// <summary>Los espacios de nombres de esas capas en todos los proyectos (el propio, Compartido y los demás).</summary>
    private static string[] EspaciosDeCapa(params string[] capas) =>
        Solucion.Componentes.SelectMany(c => capas.Select(capa => $"{c.Nombre}.{capa}")).ToArray();

    private static void Cumple(ConditionList condiciones)
    {
        var resultado = condiciones.GetResult();
        Assert.True(resultado.IsSuccessful, "Tipos que no cumplen: " + string.Join(", ", resultado.FailingTypeNames ?? []));
    }

    private static bool Es<T>(Type t) => typeof(T).IsAssignableFrom(t) && t != typeof(T);

    private static bool EsManejador(Type t) => t.GetInterfaces()
        .Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IManejador<,>));

    private static TheoryData<string> Nombres(Func<Componente, bool> filtro) =>
        new(Solucion.Componentes.Where(filtro).Select(c => c.Nombre));
}
