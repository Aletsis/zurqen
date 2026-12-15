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
    public void Cada_modulo_implementa_IModulo_con_su_ruta(string nombre)
    {
        var componente = Componente(nombre);
        var tipo = Assert.Single(
            Solucion.Ensamblado(componente).GetTypes(), t => !t.IsAbstract && Es<IModulo>(t));

        var modulo = (IModulo)Activator.CreateInstance(tipo)!;

        Assert.Equal(componente.Modulo!.ToLowerInvariant(), modulo.Ruta);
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
