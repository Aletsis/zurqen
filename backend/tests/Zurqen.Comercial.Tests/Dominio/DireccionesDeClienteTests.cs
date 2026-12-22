using Zurqen.Comercial.Dominio.Clientes;
using Zurqen.Comercial.Tests.Soporte;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Comercial.Tests.Dominio;

/// <summary>RF-COM-07: los lugares de entrega o servicio de un cliente.</summary>
public sealed class DireccionesDeClienteTests
{
    private static Resultado<DatosDeDireccionDeCliente> Datos(
        string? nombre = "Bodega",
        Resultado<Direccion>? direccion = null,
        string? referencias = null,
        string? recibe = null,
        string? telefono = null,
        bool paraEntrega = true,
        bool paraServicio = false) =>
        DatosDeDireccionDeCliente.Crear(
            nombre, direccion ?? Crear.Direccion(), referencias, recibe, telefono, paraEntrega, paraServicio);

    private static string ErrorUnico(Error? error, string campo)
    {
        var invalido = Assert.IsType<ErrorDeValidacion>(error);
        Assert.Equal([campo], invalido.Errores.Keys);
        return Assert.Single(invalido.Errores[campo]);
    }

    [Fact]
    public void Los_datos_se_limpian_y_lo_opcional_vacio_queda_sin_dato()
    {
        var datos = Datos(" Obra ", referencias: " Entre Juárez y Zaragoza ", recibe: " Ana ", telefono: "81 1234 5678")
            .Valor;
        var vacios = Datos(referencias: "  ", recibe: "", telefono: " ").Valor;

        Assert.Equal(
            ("Obra", "Entre Juárez y Zaragoza", "Ana", "8112345678"),
            (datos.Nombre, datos.Referencias, datos.Recibe, datos.Telefono));
        Assert.Equal((null, null, null), (vacios.Referencias, vacios.Recibe, vacios.Telefono));
        Assert.Equal(Crear.Direccion(), datos.Direccion);
    }

    [Fact]
    public void Los_errores_salen_juntos_y_los_de_la_direccion_dentro_de_direccion()
    {
        var error = Assert.IsType<ErrorDeValidacion>(Datos(
            null,
            Direccion.Crear(Crear.Domicilio() with { Calle = null, Municipio = "" }, Claves.CodigoPostal("64000")),
            new string('r', 251),
            new string('q', 201),
            "1",
            paraEntrega: false).Error);

        Assert.Equal(
            ["nombre", "direccion.calle", "direccion.municipio", "referencias", "recibe", "telefono", "paraEntrega"],
            error.Errores.Keys);
        Assert.Equal(
            ["Ponle un nombre de hasta 100 caracteres para reconocerla, como \"Bodega Apodaca\"."], error.Errores["nombre"]);
        Assert.Equal(["Las referencias admiten hasta 250 caracteres."], error.Errores["referencias"]);
        Assert.Equal(["El nombre de quien recibe admite hasta 200 caracteres."], error.Errores["recibe"]);
        Assert.Equal(["Marca si es para entregas, para servicios o para ambos."], error.Errores["paraEntrega"]);
    }

    [Fact]
    public void Los_limites_de_longitud_se_admiten()
    {
        Assert.True(Datos(new string('n', 100), referencias: new string('r', 250), recibe: new string('q', 200)).EsExito);
        Assert.Equal(
            "Ponle un nombre de hasta 100 caracteres para reconocerla, como \"Bodega Apodaca\".",
            ErrorUnico(Datos(new string('n', 101)).Error, "nombre"));
        Assert.True(Datos(paraEntrega: false, paraServicio: true).EsExito);
    }

    [Fact]
    public void La_primera_direccion_queda_como_predeterminada()
    {
        var cliente = Crear.Cliente();

        var bodega = cliente.AgregarDireccion(Crear.DatosDeDireccion("Bodega"));
        var obra = cliente.AgregarDireccion(Crear.DatosDeDireccion("Obra"));

        Assert.Equal(bodega.Id, cliente.DireccionPredeterminadaId);
        Assert.Equal(cliente.Id, obra.ClienteId);
        Assert.True(obra.Activa);
        Assert.Equal([bodega, obra], cliente.DireccionesActivas);
        Assert.Equal(
            ("Obra", Crear.Direccion(), true, false),
            (obra.Nombre, obra.Direccion, obra.ParaEntrega, obra.ParaServicio));
    }

    [Fact]
    public void La_predeterminada_va_primero_y_cambiarla_dice_si_cambio()
    {
        var cliente = Crear.Cliente();
        var bodega = cliente.AgregarDireccion(Crear.DatosDeDireccion("Bodega"));
        var obra = cliente.AgregarDireccion(Crear.DatosDeDireccion("Obra"));
        var taller = cliente.AgregarDireccion(Crear.DatosDeDireccion("Taller"));

        Assert.True(cliente.Predeterminar(taller));
        Assert.False(cliente.Predeterminar(taller));
        // Las demás, por id: UUID v7 creados en el mismo milisegundo no garantizan el orden de creación.
        Assert.Equal([taller, .. new[] { bodega, obra }.OrderBy(d => d.Id)], cliente.DireccionesActivas);
    }

    [Fact]
    public void Al_desactivar_la_predeterminada_pasa_a_la_activa_mas_antigua()
    {
        var cliente = Crear.Cliente();
        var bodega = cliente.AgregarDireccion(Crear.DatosDeDireccion("Bodega"));
        var obra = cliente.AgregarDireccion(Crear.DatosDeDireccion("Obra"));
        var taller = cliente.AgregarDireccion(Crear.DatosDeDireccion("Taller"));

        Assert.Null(cliente.DesactivarDireccion(obra));
        Assert.Equal(bodega.Id, cliente.DireccionPredeterminadaId);
        Assert.Same(taller, cliente.DesactivarDireccion(bodega));
        Assert.Equal(taller.Id, cliente.DireccionPredeterminadaId);
        Assert.Null(cliente.DesactivarDireccion(taller));
        Assert.Null(cliente.DireccionPredeterminadaId);
        Assert.Empty(cliente.DireccionesActivas);
        Assert.Equal(3, cliente.Direcciones.Count);
        Assert.False(obra.Activa);
    }

    [Fact]
    public void Solo_se_encuentran_las_activas_del_cliente()
    {
        var cliente = Crear.Cliente();
        var bodega = cliente.AgregarDireccion(Crear.DatosDeDireccion("Bodega"));
        var obra = cliente.AgregarDireccion(Crear.DatosDeDireccion("Obra"));
        cliente.DesactivarDireccion(obra);

        Assert.Same(bodega, cliente.DireccionActiva(bodega.Id));
        Assert.Null(cliente.DireccionActiva(obra.Id));
        Assert.Null(cliente.DireccionActiva(Guid.NewGuid()));
    }

    [Fact]
    public void Editar_regresa_si_algo_cambio()
    {
        var direccion = Crear.Cliente().AgregarDireccion(Crear.DatosDeDireccion("Bodega"));
        var otra = Datos(
            "Obra",
            Crear.Direccion("06600", "Reforma"),
            "Portón negro",
            "Luis",
            "5512345678",
            paraEntrega: false,
            paraServicio: true).Valor;

        Assert.False(direccion.Editar(Crear.DatosDeDireccion("Bodega")));
        Assert.True(direccion.Editar(otra));
        Assert.Equal(
            ("Obra", "Reforma", "06600", "Ciudad de México", "Portón negro", "Luis", "5512345678", false, true),
            (direccion.Nombre, direccion.Calle, direccion.CodigoPostal, direccion.Estado, direccion.Referencias,
                direccion.Recibe, direccion.Telefono, direccion.ParaEntrega, direccion.ParaServicio));
        Assert.False(direccion.Editar(otra));
    }
}
